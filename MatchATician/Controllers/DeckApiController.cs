using System.Text.Json;
using MatchATician.Data;
using MatchATician.Models;
using MatchATician.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MatchATician.Controllers
{
    [ApiController]
    [Route("api")]
    public class DeckApiController : ControllerBase
    {
        private const string PassedSessionKey = "Deck_PassedCandidateIds";

        private readonly ApplicationDbContext _db;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly IBallotRulesService _ballotRules;

        public DeckApiController(
            ApplicationDbContext db,
            UserManager<IdentityUser> userManager,
            IBallotRulesService ballotRules)
        {
            _db = db;
            _userManager = userManager;
            _ballotRules = ballotRules;
        }

        // GET /api/deck?position=All|President|VicePresident|Senator&includePassed=false
        [HttpGet("deck")]
        public async Task<IActionResult> GetDeck(
            [FromQuery] string? position = null,
            [FromQuery] bool includePassed = false)
        {
            var userId = _userManager.GetUserId(User);
            var passedIds = GetPassedIdsFromSession();

            var slate = userId != null ? await GetUserSlateAsync(userId, createIfMissing: false) : null;
            var currentPicks = slate?.SlatePicks.ToList() ?? new List<SlatePick>();
            var pickedCandidateIds = currentPicks.Select(p => p.CandidateId).ToHashSet();

            var slots = _ballotRules.GetSlotCounts(ToBallotPickItems(currentPicks));

            var query = _db.Candidates
                .AsNoTracking()
                .Where(c => !c.IsDeleted)
                .Include(c => c.CandidatePlatforms)
                    .ThenInclude(cp => cp.Platform)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(position) &&
                !position.Equals("All", StringComparison.OrdinalIgnoreCase) &&
                Enum.TryParse<Position>(position, ignoreCase: true, out var parsedPosition))
            {
                query = query.Where(c => c.Position == parsedPosition);
            }

            var allMatchingCandidates = await query
                .OrderBy(c => c.Position)
                .ThenBy(c => c.FullName)
                .ToListAsync();

            int totalCount = await _db.Candidates.CountAsync(c => !c.IsDeleted);

            var deckCandidates = allMatchingCandidates
                .Where(c => !pickedCandidateIds.Contains(c.Id))
                .Where(c => includePassed || !passedIds.Contains(c.Id))
                .Select(c => new DeckCandidateDto
                {
                    Id = c.Id,
                    Name = c.FullName,
                    Position = c.Position.ToString(),
                    Party = string.IsNullOrWhiteSpace(c.Party) ? "Independent" : c.Party,
                    Bio = c.Bio ?? string.Empty,
                    PhotoUrl = c.PhotoUrl ?? string.Empty,
                    Platforms = c.CandidatePlatforms
                        .Select(cp => cp.Platform.Name)
                        .OrderBy(name => name)
                        .ToList(),
                    IntegrityShort = string.IsNullOrWhiteSpace(c.IntegrityStatus) ? "Unverified" : c.IntegrityStatus,
                    IntegritySourceUrl = c.IntegritySourceUrl
                })
                .ToList();

            int reviewedCount = pickedCandidateIds.Count + passedIds.Count(id => !pickedCandidateIds.Contains(id));

            return Ok(new
            {
                isAuthenticated = userId != null,
                slots = new { pres = slots.Pres, vp = slots.Vp, sen = slots.Sen },
                reviewedCount,
                totalCount,
                passedCount = passedIds.Count,
                candidates = deckCandidates
            });
        }

        // POST /api/deck/decision
        [HttpPost("deck/decision")]
        public async Task<IActionResult> RecordDecision([FromBody] DeckDecisionRequest request)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Unauthorized(new
                {
                    requiresLogin = true,
                    message = "Please sign in as a voter to save your ballot picks."
                });
            }

            var candidate = await _db.Candidates
                .FirstOrDefaultAsync(c => c.Id == request.CandidateId && !c.IsDeleted);

            if (candidate == null)
            {
                return NotFound(new { message = "Candidate not found." });
            }

            var decision = request.Decision.Trim();
            var passedIds = GetPassedIdsFromSession();
            var slate = await GetUserSlateAsync(userId, createIfMissing: true);

            if (decision.Equals("Pass", StringComparison.OrdinalIgnoreCase))
            {
                passedIds.Add(candidate.Id);
                SavePassedIdsToSession(passedIds);

                var slotsAfterPass = _ballotRules.GetSlotCounts(ToBallotPickItems(slate!.SlatePicks));
                int pickedCount = slate.SlatePicks.Count;

                return Ok(new
                {
                    decision = "Pass",
                    slots = new { pres = slotsAfterPass.Pres, vp = slotsAfterPass.Vp, sen = slotsAfterPass.Sen },
                    reviewedCount = pickedCount + passedIds.Count,
                    passedCount = passedIds.Count
                });
            }

            if (!decision.Equals("Match", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { message = "Decision must be either 'Match' or 'Pass'." });
            }

            var currentPickItems = ToBallotPickItems(slate!.SlatePicks);
            var candidateItem = new BallotPickItem(
                candidate.Id,
                candidate.FullName,
                string.IsNullOrWhiteSpace(candidate.Party) ? "Independent" : candidate.Party,
                MapToBallotPosition(candidate.Position));

            var evaluation = _ballotRules.EvaluateMatch(
                currentPickItems,
                candidateItem,
                request.ReplaceCandidateId);

            if (evaluation.IsDuplicate)
            {
                return Conflict(new
                {
                    isDuplicate = true,
                    message = evaluation.ErrorMessage
                });
            }

            if (evaluation.RequiresReplacement)
            {
                return Conflict(new
                {
                    requiresReplacement = true,
                    position = candidate.Position.ToString(),
                    maxAllowed = evaluation.MaxAllowed,
                    message = evaluation.ErrorMessage,
                    existingPicks = evaluation.ExistingPicks.Select(p => new ExistingPickDto
                    {
                        Id = p.CandidateId,
                        Name = p.Name,
                        Party = p.Party
                    })
                });
            }

            if (!evaluation.IsAllowed)
            {
                return BadRequest(new { message = evaluation.ErrorMessage ?? "Unable to add candidate to ballot." });
            }

            // If replacing an existing pick in a full slot, remove the old one first
            if (request.ReplaceCandidateId.HasValue)
            {
                var pickToRemove = slate.SlatePicks
                    .FirstOrDefault(sp => sp.CandidateId == request.ReplaceCandidateId.Value);

                if (pickToRemove != null)
                {
                    _db.SlatePicks.Remove(pickToRemove);
                    slate.SlatePicks.Remove(pickToRemove);
                }
            }

            var newPick = new SlatePick
            {
                SlateId = slate.Id,
                CandidateId = candidate.Id,
                Candidate = candidate
            };

            _db.SlatePicks.Add(newPick);
            slate.SlatePicks.Add(newPick);

            // Remove from passed list if previously passed
            if (passedIds.Remove(candidate.Id))
            {
                SavePassedIdsToSession(passedIds);
            }

            await _db.SaveChangesAsync();

            var updatedSlots = _ballotRules.GetSlotCounts(ToBallotPickItems(slate.SlatePicks));
            int totalPicked = slate.SlatePicks.Count;

            return Ok(new
            {
                decision = "Match",
                matched = true,
                slots = new { pres = updatedSlots.Pres, vp = updatedSlots.Vp, sen = updatedSlots.Sen },
                reviewedCount = totalPicked + passedIds.Count,
                passedCount = passedIds.Count
            });
        }

        // POST /api/deck/reset-passes
        [HttpPost("deck/reset-passes")]
        public IActionResult ResetPasses()
        {
            HttpContext.Session.Remove(PassedSessionKey);
            return Ok(new { reset = true, passedCount = 0 });
        }

        // GET /api/ballot
        [HttpGet("ballot")]
        public async Task<IActionResult> GetBallot()
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Unauthorized(new { requiresLogin = true, message = "Please sign in to view your ballot." });
            }

            var slate = await GetUserSlateAsync(userId, createIfMissing: false);
            var picks = slate?.SlatePicks.ToList() ?? new List<SlatePick>();
            var slots = _ballotRules.GetSlotCounts(ToBallotPickItems(picks));

            return Ok(new
            {
                slateId = slate?.Id,
                title = slate?.Title ?? "My 2026 Ballot",
                slots = new { pres = slots.Pres, vp = slots.Vp, sen = slots.Sen },
                picks = picks
                    .OrderBy(p => p.Candidate.Position)
                    .ThenBy(p => p.Candidate.FullName)
                    .Select(p => new
                    {
                        candidateId = p.CandidateId,
                        name = p.Candidate.FullName,
                        position = p.Candidate.Position.ToString(),
                        party = string.IsNullOrWhiteSpace(p.Candidate.Party) ? "Independent" : p.Candidate.Party,
                        photoUrl = p.Candidate.PhotoUrl ?? string.Empty
                    })
            });
        }

        // DELETE /api/ballot/picks/{candidateId}
        [HttpDelete("ballot/picks/{candidateId:int}")]
        [HttpPost("ballot/picks/{candidateId:int}/remove")]
        public async Task<IActionResult> RemovePick(int candidateId)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Unauthorized(new { requiresLogin = true, message = "Please sign in to modify your ballot." });
            }

            var slate = await GetUserSlateAsync(userId, createIfMissing: false);
            if (slate == null)
            {
                return NotFound(new { message = "Ballot not found." });
            }

            var pick = slate.SlatePicks.FirstOrDefault(sp => sp.CandidateId == candidateId);
            if (pick == null)
            {
                return NotFound(new { message = "Candidate is not in your ballot." });
            }

            _db.SlatePicks.Remove(pick);
            slate.SlatePicks.Remove(pick);
            await _db.SaveChangesAsync();

            var updatedSlots = _ballotRules.GetSlotCounts(ToBallotPickItems(slate.SlatePicks));

            return Ok(new
            {
                removed = true,
                candidateId,
                slots = new { pres = updatedSlots.Pres, vp = updatedSlots.Vp, sen = updatedSlots.Sen }
            });
        }

        private async Task<Slate?> GetUserSlateAsync(string userId, bool createIfMissing)
        {
            var slate = await _db.Slates
                .Include(s => s.SlatePicks)
                    .ThenInclude(sp => sp.Candidate)
                .FirstOrDefaultAsync(s => s.UserId == userId);

            if (slate == null && createIfMissing)
            {
                slate = new Slate
                {
                    Title = "My 2026 Ballot",
                    UserId = userId,
                    CreatedAt = DateTime.UtcNow
                };
                _db.Slates.Add(slate);
                await _db.SaveChangesAsync();
            }

            return slate;
        }

        private static BallotPosition MapToBallotPosition(Position position) => position switch
        {
            Position.President => BallotPosition.President,
            Position.VicePresident => BallotPosition.VicePresident,
            Position.Senator => BallotPosition.Senator,
            _ => throw new ArgumentOutOfRangeException(nameof(position), position, "Unsupported position.")
        };

        private static IEnumerable<BallotPickItem> ToBallotPickItems(IEnumerable<SlatePick> picks)
        {
            return picks
                .Where(p => p.Candidate != null)
                .Select(p => new BallotPickItem(
                    p.CandidateId,
                    p.Candidate.FullName,
                    string.IsNullOrWhiteSpace(p.Candidate.Party) ? "Independent" : p.Candidate.Party,
                    MapToBallotPosition(p.Candidate.Position)));
        }

        private HashSet<int> GetPassedIdsFromSession()
        {
            var json = HttpContext.Session.GetString(PassedSessionKey);
            if (string.IsNullOrEmpty(json)) return new HashSet<int>();
            return JsonSerializer.Deserialize<HashSet<int>>(json) ?? new HashSet<int>();
        }

        private void SavePassedIdsToSession(HashSet<int> passedIds)
        {
            HttpContext.Session.SetString(PassedSessionKey, JsonSerializer.Serialize(passedIds));
        }
    }
}