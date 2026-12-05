using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MatchATician.Data;
using MatchATician.Models;

namespace MatchATician.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdminController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: /Admin
        public async Task<IActionResult> Index()
        {
            var candidates = await _context.Candidates
                .Where(c => !c.IsDeleted)
                .Include(c => c.Promises)
                .OrderBy(c => c.Position)
                .ThenBy(c => c.FullName)
                .ToListAsync();

            var setting = await _context.SystemSettings
                .FirstOrDefaultAsync(s => s.Key == "AccountabilityMode");

            ViewBag.AccountabilityMode = setting?.Value == "true";
            return View(candidates);
        }

        // POST: /Admin/ToggleAccountabilityMode
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleAccountabilityMode()
        {
            var setting = await _context.SystemSettings
                .FirstOrDefaultAsync(s => s.Key == "AccountabilityMode");

            if (setting == null)
            {
                setting = new SystemSetting { Key = "AccountabilityMode", Value = "true" };
                _context.SystemSettings.Add(setting);
            }
            else
            {
                setting.Value = setting.Value == "true" ? "false" : "true";
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = $"Accountability Mode turned {(setting.Value == "true" ? "ON" : "OFF")}.";
            return RedirectToAction(nameof(Index));
        }

        // POST: /Admin/ToggleWinner/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleWinner(int id)
        {
            var candidate = await _context.Candidates.FindAsync(id);
            if (candidate == null) return NotFound();

            candidate.IsWinner = !candidate.IsWinner;
            await _context.SaveChangesAsync();

            TempData["Success"] = $"{candidate.FullName} winner status updated.";
            return RedirectToAction(nameof(Index));
        }

        // POST: /Admin/UpdatePromise
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdatePromise(int promiseId, PromiseStatus status, string? evidenceUrl)
        {
            var promise = await _context.Promises.FindAsync(promiseId);
            if (promise == null) return NotFound();

            promise.Status = status;
            promise.EvidenceUrl = string.IsNullOrWhiteSpace(evidenceUrl) ? null : evidenceUrl.Trim();

            await _context.SaveChangesAsync();
            TempData["Success"] = "Promise status and evidence updated.";
            return RedirectToAction(nameof(Index));
        }
    }
}