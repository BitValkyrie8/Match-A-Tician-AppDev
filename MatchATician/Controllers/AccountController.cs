using System.Security.Claims;
using MatchATician.Data;
using MatchATician.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MatchATician.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly SignInManager<IdentityUser> _signInManager;
        private readonly ApplicationDbContext _context;

        public AccountController(
            UserManager<IdentityUser> userManager,
            SignInManager<IdentityUser> signInManager,
            ApplicationDbContext context)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _context = context;
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
            if (!ModelState.IsValid) return View(model);

            var login = model.Email.Trim();
            var user = login.Contains('@')
                ? await _userManager.FindByEmailAsync(login)
                : await _userManager.FindByNameAsync(login);
            if (user == null)
            {
                ModelState.AddModelError(string.Empty, "Invalid username/email or password.");
                return View(model);
            }

            var result = await _signInManager.PasswordSignInAsync(user, model.Password, isPersistent: false, lockoutOnFailure: true);
            if (!result.Succeeded)
            {
                ModelState.AddModelError(string.Empty, "Invalid username/email or password.");
                return View(model);
            }

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return LocalRedirect(returnUrl);

            return RedirectToAction("Index", "Home");
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult Register(string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model, string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
            if (!ModelState.IsValid) return View(model);

            var email = model.Email.Trim();
            var user = new IdentityUser { UserName = model.UserName.Trim(), Email = email, EmailConfirmed = true };
            var result = await _userManager.CreateAsync(user, model.Password);

            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                    ModelState.AddModelError(string.Empty, error.Description);
                return View(model);
            }

            var roleResult = await _userManager.AddToRoleAsync(user, "Voter");
            if (!roleResult.Succeeded)
            {
                await _userManager.DeleteAsync(user);
                foreach (var error in roleResult.Errors)
                    ModelState.AddModelError(string.Empty, error.Description);
                return View(model);
            }

            var claimResult = await _userManager.AddClaimAsync(user, new Claim("DisplayName", model.DisplayName.Trim()));
            if (!claimResult.Succeeded)
            {
                await _userManager.DeleteAsync(user);
                foreach (var error in claimResult.Errors)
                    ModelState.AddModelError(string.Empty, error.Description);
                return View(model);
            }
            await _signInManager.SignInAsync(user, isPersistent: false);

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return LocalRedirect(returnUrl);

            return RedirectToAction("Index", "Home");
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult AdminLogin()
        {
            return View();
        }

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AdminLogin(LoginViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.FindByEmailAsync(model.Email.Trim());
            if (user == null || !await _userManager.IsInRoleAsync(user, "Admin"))
            {
                ModelState.AddModelError(string.Empty, "Invalid credentials.");
                return View(model);
            }

            var result = await _signInManager.PasswordSignInAsync(user, model.Password, isPersistent: false, lockoutOnFailure: true);
            if (!result.Succeeded)
            {
                ModelState.AddModelError(string.Empty, "Invalid credentials.");
                return View(model);
            }

            return RedirectToAction("Index", "Home");
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction("Index", "Home");
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult AccessDenied()
        {
            Response.StatusCode = 403;
            return View();
        }

        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var roles = await _userManager.GetRolesAsync(user);

            // Real ballot pick count from your database (distinct candidates)
            var ballotCount = await _context.Slates
                .Where(s => s.UserId == user.Id)
                .SelectMany(s => s.SlatePicks)
                .Select(p => p.CandidateId)
                .Distinct()
                .CountAsync();

            // Real private accountability notes/feedback count
            var notesCount = await _context.VoterFeedbacks
                .Where(vf => vf.UserId == user.Id)
                .CountAsync();

            ViewBag.DisplayName = User.FindFirst("DisplayName")?.Value ?? user.UserName ?? "Voter";
            ViewBag.Email = user.Email ?? user.UserName ?? "Not provided";
            ViewBag.Role = roles.FirstOrDefault() ?? "Voter";
            ViewBag.BallotCount = ballotCount;
            ViewBag.NotesCount = notesCount;

            return View();
        }

        [Authorize]
        [HttpGet]
        public async Task<IActionResult> ExportData()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var roles = await _userManager.GetRolesAsync(user);

            var ballotPicks = await _context.Slates
                .Where(s => s.UserId == user.Id)
                .SelectMany(s => s.SlatePicks)
                .Select(p => new
                {
                    p.CandidateId
                })
                .Distinct()
                .ToListAsync();

            var feedbackCount = await _context.VoterFeedbacks
                .Where(vf => vf.UserId == user.Id)
                .CountAsync();

            var exportPayload = new
            {
                exportedAt = DateTime.UtcNow,
                profile = new
                {
                    displayName = User.FindFirst("DisplayName")?.Value ?? user.UserName,
                    userName = user.UserName,
                    email = user.Email,
                    role = roles.FirstOrDefault() ?? "Voter"
                },
                ballotProgress = new
                {
                    totalSeatsSelected = ballotPicks.Count,
                    maxSeats = 14,
                    status = ballotPicks.Count >= 14 ? "Complete" : "Draft",
                    picks = ballotPicks
                },
                privateAccountabilityNotesCount = feedbackCount
            };

            var json = System.Text.Json.JsonSerializer.Serialize(
                exportPayload,
                new System.Text.Json.JsonSerializerOptions { WriteIndented = true });

            var bytes = System.Text.Encoding.UTF8.GetBytes(json);
            return File(bytes, "application/json", $"match-a-tician-data-{user.UserName}.json");
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAccount()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            if (User.IsInRole("Admin"))
            {
                TempData["Error"] = "Admin accounts cannot be self-deleted.";
                return RedirectToAction(nameof(Profile));
            }

            var userId = user.Id;

            var feedbacks = await _context.VoterFeedbacks
                .Where(vf => vf.UserId == userId)
                .ToListAsync();
            _context.VoterFeedbacks.RemoveRange(feedbacks);

            var slates = await _context.Slates
                .Include(s => s.SlatePicks)
                .Where(s => s.UserId == userId)
                .ToListAsync();

            foreach (var slate in slates)
            {
                _context.SlatePicks.RemoveRange(slate.SlatePicks);
            }
            _context.Slates.RemoveRange(slates);

            await _context.SaveChangesAsync();

            await _signInManager.SignOutAsync();
            var result = await _userManager.DeleteAsync(user);

            if (!result.Succeeded)
            {
                TempData["Error"] = "Unable to delete account. Please try again.";
                return RedirectToAction("Index", "Home");
            }

            HttpContext.Session.Clear();
            TempData["Success"] = "Your account and all ballot data have been permanently deleted.";
            return RedirectToAction("Index", "Home");
        }
    }
}