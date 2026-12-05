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
        public async Task<IActionResult> Index(bool showDeleted = false)
        {
            var query = _context.Candidates
                .Include(c => c.Promises)
                .Include(c => c.CandidatePlatforms)
                    .ThenInclude(cp => cp.Platform)
                .AsQueryable();

            if (!showDeleted)
            {
                query = query.Where(c => !c.IsDeleted);
            }

            var candidates = await query
                .OrderBy(c => c.IsDeleted)
                .ThenBy(c => c.Position)
                .ThenBy(c => c.FullName)
                .ToListAsync();

            var setting = await _context.SystemSettings
                .FirstOrDefaultAsync(s => s.Key == "AccountabilityMode");

            ViewBag.AccountabilityMode = setting?.Value == "true";
            ViewBag.ShowDeleted = showDeleted;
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

        // --- TASK #45: Add / Edit / Soft-Delete Candidate ---

        // GET: /Admin/CreateCandidate
        [HttpGet]
        public async Task<IActionResult> CreateCandidate()
        {
            ViewBag.Platforms = await _context.Platforms.OrderBy(p => p.Name).ToListAsync();
            return View(new Candidate());
        }

        // POST: /Admin/CreateCandidate
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCandidate(Candidate model, int[] selectedPlatformIds)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.Platforms = await _context.Platforms.OrderBy(p => p.Name).ToListAsync();
                return View(model);
            }

            _context.Candidates.Add(model);
            await _context.SaveChangesAsync();

            if (selectedPlatformIds?.Length > 0)
            {
                foreach (var platformId in selectedPlatformIds)
                {
                    _context.CandidatePlatforms.Add(new CandidatePlatform
                    {
                        CandidateId = model.Id,
                        PlatformId = platformId
                    });
                }
                await _context.SaveChangesAsync();
            }

            TempData["Success"] = $"Added candidate {model.FullName}.";
            return RedirectToAction(nameof(Index));
        }

        // GET: /Admin/EditCandidate/5
        [HttpGet]
        public async Task<IActionResult> EditCandidate(int id)
        {
            var candidate = await _context.Candidates
                .Include(c => c.CandidatePlatforms)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (candidate == null) return NotFound();

            ViewBag.Platforms = await _context.Platforms.OrderBy(p => p.Name).ToListAsync();
            ViewBag.SelectedPlatformIds = candidate.CandidatePlatforms.Select(cp => cp.PlatformId).ToArray();
            return View(candidate);
        }

        // POST: /Admin/EditCandidate/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditCandidate(int id, Candidate model, int[] selectedPlatformIds)
        {
            var candidate = await _context.Candidates
                .Include(c => c.CandidatePlatforms)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (candidate == null) return NotFound();

            if (!ModelState.IsValid)
            {
                ViewBag.Platforms = await _context.Platforms.OrderBy(p => p.Name).ToListAsync();
                ViewBag.SelectedPlatformIds = selectedPlatformIds;
                return View(model);
            }

            candidate.FullName = model.FullName;
            candidate.Position = model.Position;
            candidate.Party = model.Party;
            candidate.Bio = model.Bio;
            candidate.PhotoUrl = model.PhotoUrl;
            candidate.IntegrityStatus = model.IntegrityStatus;
            candidate.IntegritySourceUrl = model.IntegritySourceUrl;
            candidate.VerifiedOn = model.VerifiedOn;

            _context.CandidatePlatforms.RemoveRange(candidate.CandidatePlatforms);
            if (selectedPlatformIds?.Length > 0)
            {
                foreach (var platformId in selectedPlatformIds)
                {
                    _context.CandidatePlatforms.Add(new CandidatePlatform
                    {
                        CandidateId = candidate.Id,
                        PlatformId = platformId
                    });
                }
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = $"Updated {candidate.FullName}.";
            return RedirectToAction(nameof(Index));
        }

        // POST: /Admin/ToggleDeleteCandidate/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleDeleteCandidate(int id)
        {
            var candidate = await _context.Candidates.FindAsync(id);
            if (candidate == null) return NotFound();

            candidate.IsDeleted = !candidate.IsDeleted;
            await _context.SaveChangesAsync();

            TempData["Success"] = candidate.IsDeleted
                ? $"{candidate.FullName} was soft-deleted (archived)."
                : $"{candidate.FullName} was restored.";
            return RedirectToAction(nameof(Index));
        }
    }
}