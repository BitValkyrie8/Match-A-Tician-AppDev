using System.Diagnostics;
using System.Security.Claims;
using MatchATician.Models;
using Microsoft.AspNetCore.Mvc;

namespace MatchATician.Controllers
{
    public class HomeController : Controller
    {
        public IActionResult Index()
        {
            bool isAuthenticated = User.Identity?.IsAuthenticated == true;

            var model = new HomeDashboardViewModel
            {
                IsAuthenticated = isAuthenticated,
                DisplayName = isAuthenticated
                    ? (User.FindFirst("DisplayName")?.Value ?? User.Identity?.Name ?? "Voter")
                    : "Guest",
                BallotStatusLabel = isAuthenticated ? "Draft" : "Guest draft",
                PresidentCount = 0,
                VicePresidentCount = 0,
                SenatorCount = 0,
                SelectedPresidentName = null,
                SelectedVicePresidentName = null,
                SelectedSenatorNames = new List<string>()
            };

            return View(model);
        }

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
        public IActionResult Contact()
        {
            var model = new ContactRequestViewModel();

            if (User.Identity?.IsAuthenticated == true)
            {
                model.Name = User.FindFirst("DisplayName")?.Value ?? User.Identity?.Name;
                model.Email = User.FindFirstValue(ClaimTypes.Email);
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Contact(ContactRequestViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // TODO: Save correction/inquiry to database or send email notification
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