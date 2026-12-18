using System.Diagnostics;
using System.Security.Claims;
using MatchATician.Data;
using MatchATician.Models;
using MatchATician.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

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

        [HttpGet]
        public IActionResult Contact()
        {
            return View(new ContactRequestViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Contact(ContactRequestViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            _db.ContactSubmissions.Add(new ContactSubmission
            {
                Category = string.IsNullOrWhiteSpace(model.Category) ? "General" : model.Category,
                Reference = model.Reference,
                Name = model.Name,
                Email = model.Email,
                Message = model.Message ?? string.Empty,
                SourceUrl = model.SourceUrl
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