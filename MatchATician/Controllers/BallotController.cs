using System.Security.Cryptography;
using MatchATician.Data;
using MatchATician.Models;
using MatchATician.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MatchATician.Controllers
{
    [Authorize(Roles = "Voter,Admin")]
    public class BallotController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly IBallotRulesService _ballotRules;

        public BallotController(
            ApplicationDbContext db,
            UserManager<IdentityUser> userManager,
            IBallotRulesService ballotRules)
        {
            _db = db;
            _userManager = userManager;
            _ballotRules = ballotRules;
        }

        // GET /Ballot
        [HttpGet("/Ballot")]
        public Task<IActionResult> Index() => BuildBallotAsync();

        // Backward-compatible path retained for existing in-app links.
        [HttpGet("Ballot/Sample")]
        public Task<IActionResult> Sample() => BuildBallotAsync();

        // GET /s/{shareToken} — Public read-only shared sample ballot
        [AllowAnonymous]
        [HttpGet("/s/{shareToken}")]
        public async Task<IActionResult> Shared(string shareToken)
        {
            if (string.IsNullOrWhiteSpace(shareToken))
            {
                return NotFound();
            }

            var normalizedToken = shareToken.Trim();
            var slate = await _db.Slates
                .AsNoTracking()
                .Include(s => s.SlatePicks)
                    .ThenInclude(sp => sp.Candidate)
                        .ThenInclude(c => c.CandidatePlatforms)
                            .ThenInclude(cp => cp.Platform)
                .FirstOrDefaultAsync(s => s.ShareToken == normalizedToken);

            if (slate == null)
            {
                return NotFound();
            }

            var viewModel = BuildSampleBallotViewModel(
                slate,
                voterName: "Shared Voter Slate",
                isReadOnlySharedView: true,
                shareUrl: null);

            return View("Shared", viewModel);
        }

        // POST /Ballot/share — Generate or return existing shareable link
        [HttpPost("/Ballot/share")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateShareLink()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
            {
                return Challenge();
            }

            var slate = await _db.Slates
                .Include(s => s.SlatePicks)
                .FirstOrDefaultAsync(s => s.UserId == userId);

            if (slate == null || !slate.SlatePicks.Any())
            {
                TempData["BallotMessage"] = "Add at least one candidate to your ballot before generating a share link.";
                return RedirectToAction(nameof(Index));
            }

            if (string.IsNullOrWhiteSpace(slate.ShareToken))
            {
                slate.ShareToken = await GenerateUniqueShareTokenAsync();
                await _db.SaveChangesAsync();
            }

            TempData["BallotMessage"] = "Shareable read-only link is ready.";
            return RedirectToAction(nameof(Index));
        }

        // POST /Ballot/share/revoke — Invalidate current share link
        [HttpPost("/Ballot/share/revoke")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RevokeShareLink()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
            {
                return Challenge();
            }

            var slate = await _db.Slates.FirstOrDefaultAsync(s => s.UserId == userId);
            if (slate != null && !string.IsNullOrWhiteSpace(slate.ShareToken))
            {
                slate.ShareToken = null;
                await _db.SaveChangesAsync();
                TempData["BallotMessage"] = "Share link revoked. Anyone with the old link will no longer have access.";
            }

            return RedirectToAction(nameof(Index));
        }

        private async Task<IActionResult> BuildBallotAsync()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
            {
                return Challenge();
            }

            var user = await _userManager.FindByIdAsync(userId);
            var slate = await _db.Slates
                .AsNoTracking()
                .Include(s => s.SlatePicks)
                    .ThenInclude(sp => sp.Candidate)
                        .ThenInclude(c => c.CandidatePlatforms)
                            .ThenInclude(cp => cp.Platform)
                .FirstOrDefaultAsync(s => s.UserId == userId);

            string? shareUrl = !string.IsNullOrWhiteSpace(slate?.ShareToken)
                ? Url.Action(nameof(Shared), "Ballot", new { shareToken = slate!.ShareToken }, Request.Scheme)
                : null;

            var viewModel = BuildSampleBallotViewModel(
                slate,
                voterName: user?.UserName ?? User.Identity?.Name ?? "Voter",
                isReadOnlySharedView: false,
                shareUrl: shareUrl);

            return View("Sample", viewModel);
        }

        private SampleBallotViewModel BuildSampleBallotViewModel(
            Slate? slate,
            string voterName,
            bool isReadOnlySharedView,
            string? shareUrl)
        {
            var activeCandidates = slate?.SlatePicks
                .Where(sp => sp.Candidate != null && !sp.Candidate.IsDeleted)
                .Select(sp => sp.Candidate)
                .ToList() ?? new List<Candidate>();

            var pickItems = activeCandidates.Select(c => new BallotPickItem(
                c.Id,
                c.FullName,
                string.IsNullOrWhiteSpace(c.Party) ? "Independent" : c.Party,
                MapToBallotPosition(c.Position)));

            var slotCounts = _ballotRules.GetSlotCounts(pickItems);
            int maxPres = _ballotRules.GetMaxAllowed(BallotPosition.President);
            int maxVp = _ballotRules.GetMaxAllowed(BallotPosition.VicePresident);
            int maxSen = _ballotRules.GetMaxAllowed(BallotPosition.Senator);

            return new SampleBallotViewModel
            {
                SlateTitle = string.IsNullOrWhiteSpace(slate?.Title) ? "My 2026 Sample Ballot" : slate.Title,
                SlateId = slate?.Id,
                Status = slate?.Status ?? SlateStatus.Draft,
                ShareToken = slate?.ShareToken,
                ShareUrl = shareUrl,
                IsReadOnlySharedView = isReadOnlySharedView,
                VoterName = voterName,
                GeneratedAt = DateTime.Now,
                PresidentCount = slotCounts.Pres,
                PresidentMax = maxPres,
                VicePresidentCount = slotCounts.Vp,
                VicePresidentMax = maxVp,
                SenatorCount = slotCounts.Sen,
                SenatorMax = maxSen,
                Sections = new List<SampleBallotSectionViewModel>
                {
                    BuildSection(
                        Position.President,
                        "President",
                        $"Vote for {maxPres}",
                        maxPres,
                        activeCandidates),
                    BuildSection(
                        Position.VicePresident,
                        "Vice President",
                        $"Vote for {maxVp}",
                        maxVp,
                        activeCandidates),
                    BuildSection(
                        Position.Senator,
                        "Senators",
                        $"Vote for up to {maxSen}",
                        maxSen,
                        activeCandidates)
                }
            };
        }

        private async Task<string> GenerateUniqueShareTokenAsync()
        {
            while (true)
            {
                // 12 random bytes -> 16-char URL-safe base64 token
                var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(12))
                    .Replace('+', '-')
                    .Replace('/', '_')
                    .TrimEnd('=');

                bool exists = await _db.Slates.AnyAsync(s => s.ShareToken == token);
                if (!exists)
                {
                    return token;
                }
            }
        }

        [HttpPost("/Ballot/picks/{candidateId:int}/remove")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemovePick(int candidateId)
        {
            var userId = _userManager.GetUserId(User);
            var slate = await _db.Slates
                .Include(item => item.SlatePicks)
                .FirstOrDefaultAsync(item => item.UserId == userId);
            var pick = slate?.SlatePicks.FirstOrDefault(item => item.CandidateId == candidateId);

            if (slate == null || pick == null)
            {
                TempData["BallotMessage"] = "That candidate is no longer in your ballot.";
                return RedirectToAction(nameof(Index));
            }

            _db.SlatePicks.Remove(pick);
            if (slate.Status == SlateStatus.Complete)
                slate.Status = SlateStatus.Draft;

            await _db.SaveChangesAsync();
            TempData["BallotMessage"] = "Candidate removed. The ballot slot is open again.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("/Ballot/confirm")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmSlate()
        {
            var userId = _userManager.GetUserId(User);
            var slate = await _db.Slates.FirstOrDefaultAsync(item => item.UserId == userId);
            if (slate == null || !await _db.SlatePicks.AnyAsync(pick => pick.SlateId == slate.Id))
            {
                TempData["BallotMessage"] = "Add at least one candidate before confirming your slate.";
                return RedirectToAction(nameof(Index));
            }

            slate.Status = SlateStatus.Complete;
            await _db.SaveChangesAsync();
            TempData["BallotMessage"] = "Your slate is confirmed as complete.";
            return RedirectToAction(nameof(Index));
        }

        private static SampleBallotSectionViewModel BuildSection(
            Position position,
            string heading,
            string instruction,
            int maxAllowed,
            IEnumerable<Candidate> allCandidates)
        {
            var picks = allCandidates
                .Where(c => c.Position == position)
                .OrderBy(c => c.FullName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(c => c.Id)
                .Select((candidate, index) => new SampleBallotPickViewModel
                {
                    SlotNumber = index + 1,
                    CandidateId = candidate.Id,
                    FullName = candidate.FullName,
                    Party = string.IsNullOrWhiteSpace(candidate.Party) ? "Independent" : candidate.Party,
                    PositionLabel = heading,
                    PhotoUrl = candidate.PhotoUrl ?? string.Empty,
                    IntegrityStatus = string.IsNullOrWhiteSpace(candidate.IntegrityStatus) ? "Unverified" : candidate.IntegrityStatus,
                    Platforms = candidate.CandidatePlatforms
                        .Select(cp => cp.Platform.Name)
                        .OrderBy(name => name)
                        .ToList()
                })
                .ToList();

            return new SampleBallotSectionViewModel
            {
                Position = position,
                Heading = heading,
                Instruction = instruction,
                SelectedCount = picks.Count,
                MaxAllowed = maxAllowed,
                Picks = picks
            };
        }

        private static BallotPosition MapToBallotPosition(Position position) => position switch
        {
            Position.President => BallotPosition.President,
            Position.VicePresident => BallotPosition.VicePresident,
            Position.Senator => BallotPosition.Senator,
            _ => throw new ArgumentOutOfRangeException(nameof(position), position, "Unsupported ballot position.")
        };
    }
}