using System.Text.Json;
using MatchATician.Data;
using MatchATician.Models;
using MatchATician.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MatchATician.Controllers
{
    [ApiController]
[AutoValidateAntiforgeryToken]
    [Route("api")]
    public class DeckApiController : ControllerBase
    {
        private const string PassedSessionKey = "Deck_PassedCandidateIds";
        private const string HistorySessionKey = "Deck_DecisionHistory";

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
            [FromQuery] bool includePassed = false,
            [FromQuery] bool includePicked = false,
            [FromQuery] string? search = null,
            [FromQuery] string? sortBy = null,
            [FromQuery] List<string>? platforms = null)
        {
            var userId = _userManager.GetUserId(User);
            var passedIds = GetPassedIdsFromSession();
            var history = GetHistoryFromSession();

            var slate = userId != null ? await GetUserSlateAsync(userId, createIfMissing: false) : null;
            var currentPicks = slate?.SlatePicks.ToList() ?? new List<SlatePick>();
            var pickedCandidateIds = currentPicks.Select(p => p.CandidateId).ToHashSet();

            var slots = _ballotRules.GetSlotCounts(ToBallotPickItems(currentPicks));

            var query = _db.Candidates
                .AsNoTracking()
                .Where(c => !c.IsDeleted)
                .Include(c => c.CandidatePlatforms)
                    .ThenInclude(cp => cp.Platform)
                .Include(c => c.Credentials)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(position) &&
                !position.Equals("All", StringComparison.OrdinalIgnoreCase) &&
                Enum.TryParse<Position>(position, ignoreCase: true, out var parsedPosition))
            {
                query = query.Where(c => c.Position == parsedPosition);
            }

            var allMatchingCandidates = await query.ToListAsync();
            var normalizedSearch = search?.Trim();
            var selectedPlatforms = (platforms ?? new List<string>())
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => name.Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var filteredCandidates = allMatchingCandidates
                .Where(candidate => string.IsNullOrWhiteSpace(normalizedSearch) ||
                    candidate.FullName.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase))
                .Where(candidate => selectedPlatforms.Count == 0 ||
                    candidate.CandidatePlatforms.Any(cp => selectedPlatforms.Contains(cp.Platform.Name)))
                .Where(candidate => includePicked || !pickedCandidateIds.Contains(candidate.Id))
                .Where(candidate => includePassed || !passedIds.Contains(candidate.Id))
                .Select(candidate => new
                {
                    Candidate = candidate,
                    PlatformMatchCount = selectedPlatforms.Count == 0
                        ? candidate.CandidatePlatforms.Count
                        : candidate.CandidatePlatforms.Count(cp => selectedPlatforms.Contains(cp.Platform.Name))
                });

            var sortedCandidates = string.Equals(sortBy, "platform", StringComparison.OrdinalIgnoreCase)
                ? filteredCandidates.OrderByDescending(item => item.PlatformMatchCount)
                    .ThenBy(item => item.Candidate.FullName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(item => item.Candidate.Id)
                : filteredCandidates.OrderBy(item => item.Candidate.FullName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(item => item.Candidate.Id);

            int totalCount = await _db.Candidates.CountAsync(c => !c.IsDeleted);

            var deckCandidates = sortedCandidates
                .Select(item => MapToDeckCandidateDto(item.Candidate, item.PlatformMatchCount,
                    pickedCandidateIds.Contains(item.Candidate.Id)))
                .ToList();

            int reviewedCount = pickedCandidateIds.Count + passedIds.Count(id => !pickedCandidateIds.Contains(id));

            return Ok(new
            {
                isAuthenticated = userId != null,
                slots = new { pres = slots.Pres, vp = slots.Vp, sen = slots.Sen },
                reviewedCount,
                totalCount,
                resultCount = deckCandidates.Count,
                passedCount = passedIds.Count,
                canUndo = history.Count > 0,
                sortBy = string.Equals(sortBy, "platform", StringComparison.OrdinalIgnoreCase) ? "platform" : "name",
                candidates = deckCandidates
            });
        }

        // GET /api/deck/passed?position=All|President|VicePresident|Senator
        [HttpGet("deck/passed")]
        public async Task<IActionResult> GetPassedCandidates([FromQuery] string? position = null)
        {
            var userId = _userManager.GetUserId(User);
            var passedIds = GetPassedIdsFromSession();

            var slate = userId != null ? await GetUserSlateAsync(userId, createIfMissing: false) : null;
            var pickedIds = slate?.SlatePicks.Select(p => p.CandidateId).ToHashSet() ?? new HashSet<int>();

            var query = _db.Candidates
                .AsNoTracking()
                .Where(c => !c.IsDeleted && passedIds.Contains(c.Id) && !pickedIds.Contains(c.Id))
                .Include(c => c.CandidatePlatforms)
                    .ThenInclude(cp => cp.Platform)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(position) &&
                !position.Equals("All", StringComparison.OrdinalIgnoreCase) &&
                Enum.TryParse<Position>(position, ignoreCase: true, out var parsedPosition))
            {
                query = query.Where(c => c.Position == parsedPosition);
            }

            var passedCandidates = await query
                .OrderBy(c => c.FullName)
                .ThenBy(c => c.Id)
                .ToListAsync();

            var dtos = passedCandidates
                .Select(c => MapToDeckCandidateDto(c, c.CandidatePlatforms.Count))
                .ToList();

            return Ok(new
            {
                passedCount = passedIds.Count(id => !pickedIds.Contains(id)),
                candidates = dtos
            });
        }

        // GET /api/candidates/{id} returns the public details used by the profile modal.
        [HttpGet("candidates/{id:int}")]
        public async Task<IActionResult> GetCandidateProfile(int id)
        {
            var candidate = await _db.Candidates
                .AsNoTracking()
                .Where(c => c.Id == id && !c.IsDeleted)
                .Include(c => c.CandidatePlatforms)
                    .ThenInclude(cp => cp.Platform)
                .Include(c => c.Promises)
                .Include(c => c.Credentials)
                .FirstOrDefaultAsync();

            if (candidate == null) return NotFound();

            var profile = new CandidateProfileDto
            {
                Id = candidate.Id,
                Name = candidate.FullName,
                Position = candidate.Position.ToString(),
                Party = string.IsNullOrWhiteSpace(candidate.Party) ? "Independent" : candidate.Party,
                Bio = candidate.Bio ?? string.Empty,
                PhotoUrl = candidate.PhotoUrl ?? string.Empty,
                Platforms = candidate.CandidatePlatforms
                    .Select(cp => cp.Platform.Name)
                    .OrderBy(name => name)
                    .ToList(),
                IntegrityStatus = string.IsNullOrWhiteSpace(candidate.IntegrityStatus) ? "Unverified" : candidate.IntegrityStatus,
                IntegritySourceUrl = candidate.IntegritySourceUrl,
                VerifiedOn = candidate.VerifiedOn,
                Credentials = candidate.Credentials
                    .OrderBy(credential => credential.Title)
                    .Select(credential => new CandidateCredentialDto
                    {
                        Title = credential.Title,
                        SourceUrl = credential.SourceUrl,
                        VerifiedOn = credential.VerifiedOn
                    })
                    .ToList(),
                Promises = candidate.Promises
                    .OrderBy(promise => promise.Id)
                    .Select(promise => new CandidatePromiseDto
                    {
                        Description = promise.Description,
                        Status = promise.Status.ToString(),
                        SourceUrl = promise.SourceUrl,
                        EvidenceUrl = promise.EvidenceUrl,
                        StatusDate = promise.StatusDate
                    })
                    .ToList()
            };

            return Ok(profile);
        }

        // POST /api/deck/decision
        [Authorize(Roles = "Voter,Admin")]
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
            var history = GetHistoryFromSession();
            var slate = await GetUserSlateAsync(userId, createIfMissing: true);

            if (decision.Equals("Pass", StringComparison.OrdinalIgnoreCase))
            {
                passedIds.Add(candidate.Id);
                SavePassedIdsToSession(passedIds);

                history.Add(new DeckHistoryItem
                {
                    CandidateId = candidate.Id,
                    CandidateName = candidate.FullName,
                    Decision = "Pass"
                });
                SaveHistoryToSession(history);

                var slotsAfterPass = _ballotRules.GetSlotCounts(ToBallotPickItems(slate!.SlatePicks));
                int pickedCount = slate.SlatePicks.Count;

                return Ok(new
                {
                    decision = "Pass",
                    slots = new { pres = slotsAfterPass.Pres, vp = slotsAfterPass.Vp, sen = slotsAfterPass.Sen },
                    reviewedCount = pickedCount + passedIds.Count(id => !slate.SlatePicks.Any(p => p.CandidateId == id)),
                    passedCount = passedIds.Count,
                    canUndo = history.Count > 0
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

            int? replacedCandidateId = null;

            // Any edit to a confirmed slate returns it to Draft for voter review.
            slate.Status = SlateStatus.Draft;

            // If replacing an existing pick in a full slot, remove the old one first
            if (request.ReplaceCandidateId.HasValue)
            {
                var pickToRemove = slate.SlatePicks
                    .FirstOrDefault(sp => sp.CandidateId == request.ReplaceCandidateId.Value);

                if (pickToRemove != null)
                {
                    replacedCandidateId = pickToRemove.CandidateId;
                    _db.SlatePicks.Remove(pickToRemove);
                    slate.SlatePicks.Remove(pickToRemove);
                }
            }

            if (!slate.SlatePicks.Any(sp => sp.CandidateId == candidate.Id))
            {
                var newPick = new SlatePick
                {
                    SlateId = slate.Id,
                    CandidateId = candidate.Id,
                    Candidate = candidate
                };

                _db.SlatePicks.Add(newPick);
            }

            // Remove from passed list if previously passed
            if (passedIds.Remove(candidate.Id))
            {
                SavePassedIdsToSession(passedIds);
            }

            await _db.SaveChangesAsync();

            history.Add(new DeckHistoryItem
            {
                CandidateId = candidate.Id,
                CandidateName = candidate.FullName,
                Decision = "Match",
                ReplacedCandidateId = replacedCandidateId
            });
            SaveHistoryToSession(history);

            var updatedSlots = _ballotRules.GetSlotCounts(ToBallotPickItems(slate.SlatePicks));
            int totalPicked = updatedSlots.Pres + updatedSlots.Vp + updatedSlots.Sen;

            return Ok(new
            {
                decision = "Match",
                matched = true,
                slots = new { pres = updatedSlots.Pres, vp = updatedSlots.Vp, sen = updatedSlots.Sen },
                reviewedCount = totalPicked + passedIds.Count(id => !slate.SlatePicks.Any(p => p.CandidateId == id)),
                passedCount = passedIds.Count,
                canUndo = history.Count > 0
            });
        }

        // POST /api/deck/undo
        [Authorize(Roles = "Voter,Admin")]
        [HttpPost("deck/undo")]
        public async Task<IActionResult> UndoLastDecision()
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Unauthorized(new
                {
                    requiresLogin = true,
                    message = "Please sign in to undo deck decisions."
                });
            }

            var history = GetHistoryFromSession();
            if (history.Count == 0)
            {
                return BadRequest(new { message = "No recent decision to undo." });
            }

            var last = history[^1];
            history.RemoveAt(history.Count - 1);

            var passedIds = GetPassedIdsFromSession();
            passedIds.Remove(last.CandidateId);
            SavePassedIdsToSession(passedIds);

            var slate = await GetUserSlateAsync(userId, createIfMissing: false);

            if (last.Decision.Equals("Match", StringComparison.OrdinalIgnoreCase) && slate != null)
            {
                slate.Status = SlateStatus.Draft;
                var pickToRemove = slate.SlatePicks
                    .FirstOrDefault(sp => sp.CandidateId == last.CandidateId);

                if (pickToRemove != null)
                {
                    _db.SlatePicks.Remove(pickToRemove);
                    slate.SlatePicks.Remove(pickToRemove);
                }

                if (last.ReplacedCandidateId.HasValue &&
                    !slate.SlatePicks.Any(sp => sp.CandidateId == last.ReplacedCandidateId.Value))
                {
                    var restoredCandidate = await _db.Candidates
                        .FirstOrDefaultAsync(c => c.Id == last.ReplacedCandidateId.Value && !c.IsDeleted);

                    if (restoredCandidate != null)
                    {
                        var restoredPick = new SlatePick
                        {
                            SlateId = slate.Id,
                            CandidateId = restoredCandidate.Id,
                            Candidate = restoredCandidate
                        };
                        _db.SlatePicks.Add(restoredPick);
                    }
                }

                await _db.SaveChangesAsync();
            }

            SaveHistoryToSession(history);

            var currentPicks = slate?.SlatePicks.ToList() ?? new List<SlatePick>();
            var updatedSlots = _ballotRules.GetSlotCounts(ToBallotPickItems(currentPicks));
            int totalPicked = currentPicks.Count;

            return Ok(new
            {
                undone = true,
                candidateId = last.CandidateId,
                candidateName = last.CandidateName,
                decision = last.Decision,
                slots = new { pres = updatedSlots.Pres, vp = updatedSlots.Vp, sen = updatedSlots.Sen },
                reviewedCount = totalPicked + passedIds.Count(id => !currentPicks.Any(p => p.CandidateId == id)),
                passedCount = passedIds.Count,
                canUndo = history.Count > 0
            });
        }

        // POST /api/deck/restore/{candidateId}
        [Authorize(Roles = "Voter,Admin")]
        [HttpPost("deck/restore/{candidateId:int}")]
        [HttpPost("deck/passed/{candidateId:int}/restore")]
        public async Task<IActionResult> RestorePassedCandidate(int candidateId)
        {
            var passedIds = GetPassedIdsFromSession();
            bool wasPassed = passedIds.Remove(candidateId);
            if (wasPassed)
            {
                SavePassedIdsToSession(passedIds);
            }

            var history = GetHistoryFromSession();
            int removedHistory = history.RemoveAll(h =>
                h.CandidateId == candidateId &&
                h.Decision.Equals("Pass", StringComparison.OrdinalIgnoreCase));
            if (removedHistory > 0)
            {
                SaveHistoryToSession(history);
            }

            var userId = _userManager.GetUserId(User);
            var slate = userId != null ? await GetUserSlateAsync(userId, createIfMissing: false) : null;
            var currentPicks = slate?.SlatePicks.ToList() ?? new List<SlatePick>();
            var slots = _ballotRules.GetSlotCounts(ToBallotPickItems(currentPicks));

            return Ok(new
            {
                restored = true,
                candidateId,
                slots = new { pres = slots.Pres, vp = slots.Vp, sen = slots.Sen },
                reviewedCount = currentPicks.Count + passedIds.Count(id => !currentPicks.Any(p => p.CandidateId == id)),
                passedCount = passedIds.Count,
                canUndo = history.Count > 0
            });
        }

        // POST /api/deck/reset-passes
        [Authorize(Roles = "Voter,Admin")]
        [HttpPost("deck/reset-passes")]
        public IActionResult ResetPasses()
        {
            HttpContext.Session.Remove(PassedSessionKey);

            var history = GetHistoryFromSession();
            int removed = history.RemoveAll(h => h.Decision.Equals("Pass", StringComparison.OrdinalIgnoreCase));
            if (removed > 0)
            {
                SaveHistoryToSession(history);
            }

            return Ok(new
            {
                reset = true,
                passedCount = 0,
                canUndo = history.Count > 0
            });
        }

        // GET /api/ballot
        [Authorize(Roles = "Voter,Admin")]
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
                status = slate?.Status.ToString() ?? SlateStatus.Draft.ToString(),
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
        [Authorize(Roles = "Voter,Admin")]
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
            slate.Status = SlateStatus.Draft;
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

        private static DeckCandidateDto MapToDeckCandidateDto(Candidate candidate, int platformMatchCount, bool isInBallot = false)
        {
            return new DeckCandidateDto
            {
                Id = candidate.Id,
                Name = candidate.FullName,
                Position = candidate.Position.ToString(),
                Party = string.IsNullOrWhiteSpace(candidate.Party) ? "Independent" : candidate.Party,
                Bio = candidate.Bio ?? string.Empty,
                PhotoUrl = candidate.PhotoUrl ?? string.Empty,
                Platforms = candidate.CandidatePlatforms
                    .Select(cp => cp.Platform.Name)
                    .OrderBy(name => name)
                    .ToList(),
                IntegrityShort = string.IsNullOrWhiteSpace(candidate.IntegrityStatus) ? "Unverified" : candidate.IntegrityStatus,
                IntegritySourceUrl = candidate.IntegritySourceUrl,
                PlatformMatchCount = platformMatchCount,
                VerifiedCredentialCount = candidate.Credentials.Count,
                IsInBallot = isInBallot
            };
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
                .Where(p => p.Candidate != null && !p.Candidate.IsDeleted)
                .GroupBy(p => p.CandidateId)
                .Select(g => g.First())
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

        private List<DeckHistoryItem> GetHistoryFromSession()
        {
            var json = HttpContext.Session.GetString(HistorySessionKey);
            if (string.IsNullOrEmpty(json)) return new List<DeckHistoryItem>();
            return JsonSerializer.Deserialize<List<DeckHistoryItem>>(json) ?? new List<DeckHistoryItem>();
        }

        private void SaveHistoryToSession(List<DeckHistoryItem> history)
        {
            HttpContext.Session.SetString(HistorySessionKey, JsonSerializer.Serialize(history));
        }

        private sealed class DeckHistoryItem
        {
            public int CandidateId { get; set; }
            public string CandidateName { get; set; } = string.Empty;
            public string Decision { get; set; } = string.Empty;
            public int? ReplacedCandidateId { get; set; }
        }
    }
}
