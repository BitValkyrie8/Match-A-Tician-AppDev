using System.Diagnostics;
using System.Security.Claims;
using MatchATician.Data;
using MatchATician.Models;
using MatchATician.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace MatchATician.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly IBallotRulesService _ballotRules;

        public HomeController(
            ApplicationDbContext db,
            UserManager<IdentityUser> userManager,
            IBallotRulesService ballotRules)
        {
            _db = db;
            _userManager = userManager;
            _ballotRules = ballotRules;
        }

        public async Task<IActionResult> Index()
        {
            bool isAuthenticated = User.Identity?.IsAuthenticated == true;
            var userId = isAuthenticated ? _userManager.GetUserId(User) : null;
            var slate = userId == null
                ? null
                : await _db.Slates
                    .AsNoTracking()
                    .Include(item => item.SlatePicks)
                        .ThenInclude(pick => pick.Candidate)
                    .FirstOrDefaultAsync(item => item.UserId == userId);

            var selectedCandidates = slate?.SlatePicks
                .Where(pick => pick.Candidate != null && !pick.Candidate.IsDeleted)
                .Select(pick => pick.Candidate)
                .ToList() ?? new List<Candidate>();
            var currentPicks = selectedCandidates.Select(candidate => new BallotPickItem(
                candidate.Id,
                candidate.FullName,
                candidate.Party ?? string.Empty,
                MapToBallotPosition(candidate.Position)));
            var slotCounts = _ballotRules.GetSlotCounts(currentPicks);

            var model = new HomeDashboardViewModel
            {
                IsAuthenticated = isAuthenticated,
                DisplayName = isAuthenticated
                    ? (User.FindFirst("DisplayName")?.Value ?? User.Identity?.Name ?? "Voter")
                    : "Guest",
                BallotStatusLabel = isAuthenticated
                    ? (slate?.Status == SlateStatus.Complete ? "Confirmed" : "Draft")
                    : "Guest draft",
                PresidentCount = slotCounts.Pres,
                VicePresidentCount = slotCounts.Vp,
                SenatorCount = slotCounts.Sen,
                SelectedPresidentName = selectedCandidates.FirstOrDefault(candidate => candidate.Position == Position.President)?.FullName,
                SelectedVicePresidentName = selectedCandidates.FirstOrDefault(candidate => candidate.Position == Position.VicePresident)?.FullName,
                SelectedSenatorNames = selectedCandidates
                    .Where(candidate => candidate.Position == Position.Senator)
                    .Select(candidate => candidate.FullName)
                    .ToList()
            };

            ViewBag.BallotCount = model.TotalSelected;
            return View(model);
        }

        private static BallotPosition MapToBallotPosition(Position position) => position switch
        {
            Position.President => BallotPosition.President,
            Position.VicePresident => BallotPosition.VicePresident,
            Position.Senator => BallotPosition.Senator,
            _ => throw new ArgumentOutOfRangeException(nameof(position), position, "Unsupported ballot position.")
        };

        public IActionResult Privacy()
        {
            return View();
        }

        public IActionResult Terms()
        {
            return View();
        }

        public IActionResult Cookies()
        {
            return View();
        }

        public IActionResult Methodology()
        {
            return View();
        }

        [HttpGet]
        public IActionResult Team()
        {
            return View();
        }

        private const int MaxSubmissionsPerWindow = 5;
        private static readonly TimeSpan SubmissionWindow = TimeSpan.FromHours(24);
        private const string GuestKeyCookie = "mat_contact_key";

        private string GetOrCreateSubmitterKey(out bool isNewCookie)
        {
            isNewCookie = false;
            var userId = _userManager.GetUserId(User);
            if (!string.IsNullOrWhiteSpace(userId))
            {
                return $"user:{userId}";
            }

            var token = Request.Cookies[GuestKeyCookie];
            if (string.IsNullOrWhiteSpace(token))
            {
                token = Guid.NewGuid().ToString("N");
                isNewCookie = true;
            }

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var raw = $"{token}|{ip}";
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
            return $"guest:{hash[..32]}";
        }

        private void SetGuestKeyCookie(string token)
        {
            Response.Cookies.Append(GuestKeyCookie, token, new CookieOptions
            {
                Expires = DateTimeOffset.UtcNow.AddDays(30),
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                IsEssential = true
            });
        }

        [HttpGet]
        public async Task<IActionResult> Contact()
        {
            var cutoff = DateTime.UtcNow - SubmissionWindow;
            var key = GetOrCreateSubmitterKey(out var isNewCookie);
            if (isNewCookie)
            {
                var rawCookie = Request.Cookies[GuestKeyCookie] ?? Guid.NewGuid().ToString("N");
                SetGuestKeyCookie(rawCookie);
            }

            var used = await _db.ContactSubmissions.AsNoTracking()
                .CountAsync(s => s.SubmitterKey == key && s.CreatedAtUtc >= cutoff);

            ViewBag.SubmissionsUsed = used;
            ViewBag.SubmissionsLimit = MaxSubmissionsPerWindow;
            return View(new ContactRequestViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Contact(ContactRequestViewModel model)
        {
            var cutoff = DateTime.UtcNow - SubmissionWindow;
            var userId = _userManager.GetUserId(User);
            var existingCookie = Request.Cookies[GuestKeyCookie];
            var cookieToken = string.IsNullOrWhiteSpace(existingCookie) ? Guid.NewGuid().ToString("N") : existingCookie;

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var submitterKey = !string.IsNullOrWhiteSpace(userId)
                ? $"user:{userId}"
                : $"guest:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{cookieToken}|{ip}")))[..32]}";

            var used = await _db.ContactSubmissions.AsNoTracking()
                .CountAsync(s => s.SubmitterKey == submitterKey && s.CreatedAtUtc >= cutoff);

            ViewBag.SubmissionsUsed = used;
            ViewBag.SubmissionsLimit = MaxSubmissionsPerWindow;

            if (used >= MaxSubmissionsPerWindow)
            {
                ModelState.AddModelError(string.Empty,
                    $"You have reached the limit of {MaxSubmissionsPerWindow} contact/correction requests per 24 hours.");
                return View(model);
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (string.IsNullOrWhiteSpace(userId) && string.IsNullOrWhiteSpace(existingCookie))
            {
                SetGuestKeyCookie(cookieToken);
            }

            _db.ContactSubmissions.Add(new ContactSubmission
            {
                Category = string.IsNullOrWhiteSpace(model.Category) ? "General" : model.Category,
                Reference = model.Reference,
                Name = model.Name,
                Email = model.Email,
                Message = model.Message ?? string.Empty,
                SourceUrl = model.SourceUrl,
                Status = InquiryStatus.New,
                SubmitterKey = submitterKey
            });
            await _db.SaveChangesAsync();

            TempData["ContactSuccess"] = "Your message or correction request has been received. Thank you for helping keep Match-A-Tician accurate.";
            return RedirectToAction(nameof(Contact));
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}