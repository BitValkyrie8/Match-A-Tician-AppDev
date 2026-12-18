using MatchATician.Data;
using MatchATician.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;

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

        private void RecordAudit(string action, string entityType, string? entityId, string details)
        {
            _context.AuditLogs.Add(new AuditLog
            {
                AdminUserId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown",
                AdminEmail = User.Identity?.Name ?? "unknown",
                Action = action,
                EntityType = entityType,
                EntityId = entityId,
                Details = details.Length > 500 ? details[..500] : details,
                CreatedAtUtc = DateTime.UtcNow
            });
        }

        private const string AuditSeenCookie = "mat_audit_seen";

        // Feeds the sidebar badges (Inquiries count, Audit Log "New")
        public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            ViewBag.InquiryCount = await _context.ContactSubmissions
            .CountAsync(s => s.Status == InquiryStatus.New || s.Status == InquiryStatus.InReview);

            var latestId = await _context.AuditLogs.MaxAsync(a => (int?)a.Id) ?? 0;
            var hasSeen = int.TryParse(Request.Cookies[AuditSeenCookie], out var seenId);
            if (!hasSeen) SetAuditSeen(latestId);
            ViewBag.AuditUnseen = hasSeen && latestId > seenId;

            await next();
        }

        private void SetAuditSeen(int id) =>
            Response.Cookies.Append(AuditSeenCookie, id.ToString(), new CookieOptions
            {
                Expires = DateTimeOffset.UtcNow.AddYears(1),
                HttpOnly = true,
                SameSite = SameSiteMode.Lax
            });

        private static bool IsHttpUrl(string value) =>
            Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        // ---------- Accountability tab ----------
        // REPLACE everything in AdminController.cs from this comment down to (but NOT including)
        // the "// ---------- Inquiries tab ----------" comment with this code.
        // SavePromiseStatus is unchanged but included so nothing is lost.

        // GET: /Admin/Accountability?pos=&showAll=&open=
        [HttpGet]
        public async Task<IActionResult> Accountability(string? pos, bool showAll = false, int? open = null)
        {
            var setting = await _context.SystemSettings.AsNoTracking()
                .FirstOrDefaultAsync(s => s.Key == "AccountabilityMode");

            var candidates = await _context.Candidates.AsNoTracking()
                .Where(c => !c.IsDeleted)
                .Include(c => c.Promises.Where(p => !p.IsDeleted).OrderBy(p => p.Id))
                    .ThenInclude(p => p.History)
                .ToListAsync();

            Position? posFilter = Enum.TryParse<Position>(pos, true, out var parsed) ? parsed : (Position?)null;

            var winnerRows = candidates
                .Where(c => posFilter == null || c.Position == posFilter)
                .OrderBy(c => AdminDisplay.PositionLabel(c.Position), StringComparer.OrdinalIgnoreCase)
                .ThenBy(c => c.FullName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var tracker = candidates
                .Where(c => showAll || c.IsWinner)
                .OrderByDescending(c => c.IsWinner)
                .ThenBy(c => AdminDisplay.PositionLabel(c.Position), StringComparer.OrdinalIgnoreCase)
                .ThenBy(c => c.FullName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return View(new AdminAccountabilityViewModel
            {
                ModeActive = string.Equals(setting?.Value, "true", StringComparison.OrdinalIgnoreCase),
                Pos = posFilter?.ToString(),
                ShowAll = showAll,
                OpenCandidateId = open,
                Today = DateTime.Now.Date,
                WinnerRows = winnerRows,
                Tracker = tracker
            });
        }

        // Applies ticked winners (only for rows shown on the page) and enforces limits.
        // Returns an error message, or null if OK. Caller must SaveChanges.
        private async Task<string?> ApplyWinnersAsync(int[]? winnerIds, int[]? visibleIds)
        {
            if (visibleIds == null || visibleIds.Length == 0) return null;

            var win = (winnerIds ?? Array.Empty<int>()).ToHashSet();
            var vis = visibleIds.ToHashSet();
            var all = await _context.Candidates.Where(c => !c.IsDeleted).ToListAsync();

            foreach (var c in all.Where(c => vis.Contains(c.Id)))
                c.IsWinner = win.Contains(c.Id);

            foreach (var g in all.Where(c => c.IsWinner).GroupBy(c => c.Position))
            {
                int max = g.Key == Position.Senator ? 12 : 1;
                if (g.Count() > max)
                {
                    _context.ChangeTracker.Clear(); // discard the changes
                    return $"Max {max} winner(s) allowed for {AdminDisplay.PositionLabel(g.Key)}.";
                }
            }

            RecordAudit("SaveWinners", "Candidate", null,
                $"Winners saved: {all.Count(c => c.IsWinner)} total");
            return null;
        }

        // POST: /Admin/SaveWinners
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveWinners(int[]? winnerIds, int[]? visibleIds, string? pos, bool showAll)
        {
            var err = await ApplyWinnersAsync(winnerIds, visibleIds);
            if (err != null)
            {
                Toast(err, "danger");
                return RedirectToAction(nameof(Accountability), new { pos, showAll });
            }

            await _context.SaveChangesAsync();
            Toast("Winners saved.");
            return RedirectToAction(nameof(Accountability), new { pos, showAll });
        }

        // POST: /Admin/SetAccountabilityMode  (also saves the ticked winners)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetAccountabilityMode(
            bool active, string? pos, bool showAll, int[]? winnerIds, int[]? visibleIds)
        {
            var err = await ApplyWinnersAsync(winnerIds, visibleIds);
            if (err != null)
            {
                Toast(err, "danger");
                return RedirectToAction(nameof(Accountability), new { pos, showAll });
            }

            var setting = await _context.SystemSettings.FirstOrDefaultAsync(s => s.Key == "AccountabilityMode");
            if (setting == null)
            {
                setting = new SystemSetting { Key = "AccountabilityMode" };
                _context.SystemSettings.Add(setting);
            }
            setting.Value = active ? "true" : "false";

            RecordAudit("SetAccountabilityMode", "SystemSetting", "AccountabilityMode",
                $"Accountability Mode set to {(active ? "ACTIVE" : "PRE-ELECTION")}");
            await _context.SaveChangesAsync();

            Toast("Accountability mode updated.");
            return RedirectToAction(nameof(Accountability), new { pos, showAll });
        }

        // POST: /Admin/SavePromiseStatus  (unchanged)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SavePromiseStatus(
            int promiseId, PromiseStatus status, string? evidenceUrl, DateTime? statusDate, string? pos, bool showAll)
        {
            var promise = await _context.Promises
                .Include(p => p.Candidate)
                .FirstOrDefaultAsync(p => p.Id == promiseId && !p.IsDeleted);
            if (promise == null) return NotFound();

            var evidence = evidenceUrl?.Trim() ?? string.Empty;
            var date = statusDate?.Date;
            var today = DateTime.Now.Date;
            string? error = null;

            if (status == PromiseStatus.Fulfilled)
            {
                if (evidence.Length == 0 || !IsHttpUrl(evidence))
                    error = "Fulfilled promises require a valid http:// or https:// Evidence URL.";
                else if (date == null || date > today)
                    error = "Fulfilled promises require a Status date (not in the future).";
            }
            else
            {
                if (evidence.Length > 0 && !IsHttpUrl(evidence))
                    error = "Evidence URL must be a valid http:// or https:// URL.";
                else if (date != null && date > today)
                    error = "Status date cannot be in the future.";
            }

            if (error != null)
            {
                TempData["TrackerError"] = $"{promiseId}|{error}";
                return RedirectToAction(nameof(Accountability), new { pos, showAll, open = promise.CandidateId });
            }

            var oldStatus = promise.Status;
            promise.Status = status;
            promise.EvidenceUrl = evidence.Length == 0 ? null : evidence;
            promise.StatusDate = date;

            _context.PromiseHistories.Add(new PromiseHistory
            {
                PromiseId = promise.Id,
                ChangedAtUtc = DateTime.UtcNow,
                AdminEmail = User.Identity?.Name ?? "unknown",
                OldStatus = oldStatus,
                NewStatus = status,
                StatusDate = date,
                EvidenceUrl = promise.EvidenceUrl
            });

            RecordAudit("UpdatePromise", "Promise", promise.Id.ToString(),
                $"Promise updated for {promise.Candidate.FullName} (\"{promise.Description}\"): " +
                $"{PromiseDisplay.Label(oldStatus)} → {PromiseDisplay.Label(status)}");
            await _context.SaveChangesAsync();

            TempData["Toast"] = $"Saved promise status ({PromiseDisplay.Label(status)}).";
            TempData["ToastKind"] = "success";
            return RedirectToAction(nameof(Accountability), new { pos, showAll, open = promise.CandidateId });
        }
        // ---------- Inquiries tab ----------

        // ---------- Inquiries tab ----------

        // GET: /Admin/Inquiries?status=
        [HttpGet]
        public async Task<IActionResult> Inquiries(InquiryStatus? status = null)
        {
            var query = _context.ContactSubmissions.AsNoTracking().AsQueryable();
            if (status.HasValue)
            {
                query = query.Where(s => s.Status == status.Value);
            }

            ViewBag.StatusFilter = status;
            var items = await query
                .OrderBy(s => s.Status == InquiryStatus.Addressed || s.Status == InquiryStatus.Dismissed ? 1 : 0)
                .ThenByDescending(s => s.CreatedAtUtc)
                .ToListAsync();

            return View(items);
        }

        // POST: /Admin/UpdateInquiryStatus
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateInquiryStatus(
            int id, InquiryStatus status, string? adminNotes, InquiryStatus? filterStatus)
        {
            var item = await _context.ContactSubmissions.FirstOrDefaultAsync(s => s.Id == id);
            if (item == null) return NotFound();

            var oldStatus = item.Status;
            var cleanNotes = string.IsNullOrWhiteSpace(adminNotes) ? null : adminNotes.Trim();
            if (cleanNotes != null && cleanNotes.Length > 500)
                cleanNotes = cleanNotes[..500];

            item.Status = status;
            item.AdminNotes = cleanNotes;
            item.ReviewedBy = User.Identity?.Name ?? User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "admin";
            item.ReviewedAtUtc = DateTime.UtcNow;

            RecordAudit(
                "UpdateInquiryStatus",
                "ContactSubmission",
                item.Id.ToString(),
                $"Inquiry #{item.Id} ({item.Category}): {oldStatus} → {status}" +
                (cleanNotes != null ? $" | Note: {cleanNotes}" : string.Empty));

            await _context.SaveChangesAsync();

            Toast($"Inquiry #{item.Id} marked as {status}.");
            return RedirectToAction(nameof(Inquiries), new { status = filterStatus });
        }

        // ---------- Audit Log tab ----------
        // Named "Audit" (not "AuditLog") so it doesn't collide with the AuditLog model type inside this class.

        // GET: /Admin/Audit
        [HttpGet]
        public async Task<IActionResult> Audit()
        {
            var logs = await _context.AuditLogs.AsNoTracking()
                .OrderByDescending(a => a.CreatedAtUtc)
                .ThenByDescending(a => a.Id)
                .Take(200)
                .ToListAsync();

            var latestId = await _context.AuditLogs.MaxAsync(a => (int?)a.Id) ?? 0;
            SetAuditSeen(latestId);
            ViewBag.AuditUnseen = false;

            return View(logs);
        }

        // GET: /Admin?q=&pos=&page=
        public async Task<IActionResult> Index(string? q, string? pos, int page = 1)
        {
            var query = _context.Candidates.AsNoTracking().Where(c => !c.IsDeleted);

            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim().ToLower();
                query = query.Where(c => c.FullName.ToLower().Contains(term)
                                      || (c.Party != null && c.Party.ToLower().Contains(term)));
            }

            if (Enum.TryParse<Position>(pos, ignoreCase: true, out var position))
            {
                query = query.Where(c => c.Position == position);
            }
            else
            {
                pos = null;
            }

            const int perPage = 10;
            var total = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)perPage));
            page = Math.Clamp(page, 1, totalPages);

            var rows = await query
                .OrderBy(c => c.Id)
                .Skip((page - 1) * perPage)
                .Take(perPage)
                .ToListAsync();

            return View(new AdminCandidateListViewModel
            {
                Rows = rows,
                Q = q,
                Pos = pos,
                Page = page,
                PerPage = perPage,
                Total = total,
                TotalPages = totalPages
            });
        }

        // POST: /Admin/DeleteCandidate/5  (soft delete, same as the prototype's Delete button)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCandidate(int id, string? q, string? pos, int page = 1)
        {
            var candidate = await _context.Candidates.FindAsync(id);
            if (candidate == null || candidate.IsDeleted) return NotFound();

            candidate.IsDeleted = true;
            RecordAudit("DeleteCandidate", "Candidate", candidate.Id.ToString(), $"Deleted candidate: {candidate.FullName}");
            await _context.SaveChangesAsync();

            TempData["Toast"] = $"Deleted {candidate.FullName}.";
            TempData["ToastKind"] = "danger";
            return RedirectToAction(nameof(Index), new { q, pos, page });
        }

        // ---------- Add / Edit candidate ----------
        private record TagDto(int Id, string Name, int Count);

        private static string NormalizeTab(string? t) => t is "promises" or "integrity" ? t : "details";

        private void Toast(string message, string kind = "success")
        {
            TempData["Toast"] = message;
            TempData["ToastKind"] = kind;
        }

        private async Task FillFormExtrasAsync(CandidateFormViewModel vm)
        {
            vm.Tags = await _context.Platforms.AsNoTracking()
                .Where(p => !p.IsDeleted).OrderBy(p => p.Name).ToListAsync();
            if (vm.Id != null)
            {
                vm.Promises = await _context.Promises.AsNoTracking()
                    .Where(p => p.CandidateId == vm.Id && !p.IsDeleted).OrderBy(p => p.Id).ToListAsync();
            }
        }

        private async Task<CandidateFormViewModel?> LoadFormAsync(int id, string? tab, int? editPromise = null)
        {
            var c = await _context.Candidates.AsNoTracking()
                .Include(x => x.CandidatePlatforms)
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
            if (c == null) return null;

            var vm = new CandidateFormViewModel
            {
                Id = c.Id,
                Tab = NormalizeTab(tab),
                EditPromiseId = editPromise,
                FullName = c.FullName,
                Position = c.Position,
                Party = c.Party,
                Bio = c.Bio,
                PhotoUrl = c.PhotoUrl,
                IntegrityStatus = AdminDisplay.NormalizeIntegrity(c.IntegrityStatus),
                IntegritySourceUrl = c.IntegritySourceUrl,
                VerifiedOn = c.VerifiedOn,
                IntegrityNotes = c.IntegrityNotes,
                SelectedPlatformIds = c.CandidatePlatforms.Select(cp => cp.PlatformId).ToList()
            };
            await FillFormExtrasAsync(vm);
            return vm;
        }

        [HttpGet]
        public async Task<IActionResult> CreateCandidate(string? tab)
        {
            var vm = new CandidateFormViewModel { Tab = NormalizeTab(tab) };
            await FillFormExtrasAsync(vm);
            return View("CandidateForm", vm);
        }

        [HttpGet]
        public async Task<IActionResult> EditCandidate(int id, string? tab, int? editPromise)
        {
            var vm = await LoadFormAsync(id, tab, editPromise);
            if (vm == null) return NotFound();
            return View("CandidateForm", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> CreateCandidate(CandidateFormViewModel vm, IFormFile? photoFile, string? photoUrlInput, bool removePhoto)
            => SaveDetailsAsync(null, vm, photoFile, photoUrlInput, removePhoto);

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> EditCandidate(int id, CandidateFormViewModel vm, IFormFile? photoFile, string? photoUrlInput, bool removePhoto)
            => SaveDetailsAsync(id, vm, photoFile, photoUrlInput, removePhoto);

        private async Task<IActionResult> SaveDetailsAsync(
            int? id, CandidateFormViewModel vm, IFormFile? photoFile, string? photoUrlInput, bool removePhoto)
        {
            Candidate? existing = null;
            if (id != null)
            {
                existing = await _context.Candidates.Include(c => c.CandidatePlatforms)
                    .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);
                if (existing == null) return NotFound();
            }

            var today = DateTime.Now.Date;
            vm.Id = id;
            vm.Tab = "details";
            vm.FullName = (vm.FullName ?? string.Empty).Trim();
            vm.Party = string.IsNullOrWhiteSpace(vm.Party) ? "Independent" : vm.Party.Trim();
            vm.Bio = vm.Bio?.Trim();
            vm.IntegrityStatus = AdminDisplay.NormalizeIntegrity(vm.IntegrityStatus);
            vm.IntegritySourceUrl = vm.IntegritySourceUrl?.Trim();
            vm.PhotoUrl = existing?.PhotoUrl;
            vm.IntegrityNotes = existing?.IntegrityNotes;

            bool needsSrc = vm.IntegrityStatus != AdminDisplay.NotReviewed;
            string? error = null;
            string? photo = existing?.PhotoUrl;
            var urlIn = photoUrlInput?.Trim() ?? string.Empty;

            if (vm.FullName.Length == 0) error = "Full Name is required.";
            else if (vm.Bio != null && vm.Bio.Length > 500) error = "Bio must be 500 characters or fewer.";
            else if (urlIn.Length > 0 && !IsHttpUrl(urlIn)) error = "Enter a valid http:// or https:// image URL.";
            else if (photoFile != null && photoFile.Length > 0)
            {
                var allowed = new[] { "image/jpeg", "image/png", "image/webp" };
                if (!allowed.Contains(photoFile.ContentType)) error = "Invalid file type. Please choose a JPG, PNG, or WEBP image.";
                else if (photoFile.Length > 2 * 1024 * 1024) error = "Image exceeds 2 MB maximum size.";
                else
                {
                    using var ms = new MemoryStream();
                    await photoFile.CopyToAsync(ms);
                    photo = $"data:{photoFile.ContentType};base64,{Convert.ToBase64String(ms.ToArray())}";
                }
            }
            else if (removePhoto) photo = null;
            else if (urlIn.Length > 0) photo = urlIn;
            else if (photo == null || !photo.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) photo = null;

            if (error == null && needsSrc)
            {
                if (string.IsNullOrEmpty(vm.IntegritySourceUrl) || !IsHttpUrl(vm.IntegritySourceUrl))
                    error = "A valid http:// or https:// Source URL is required for this integrity status.";
                else if (vm.VerifiedOn == null || vm.VerifiedOn.Value.Date > today)
                    error = "Verified on date is required and cannot be in the future.";
            }

            if (error != null)
            {
                vm.Error = error;
                await FillFormExtrasAsync(vm);
                return View("CandidateForm", vm);
            }

            var tagIds = vm.SelectedPlatformIds.Count == 0
                ? new List<int>()
                : await _context.Platforms
                    .Where(p => vm.SelectedPlatformIds.Contains(p.Id) && !p.IsDeleted)
                    .Select(p => p.Id).ToListAsync();
            var sourceUrl = needsSrc ? vm.IntegritySourceUrl : null;
            var verified = needsSrc ? vm.VerifiedOn?.Date : null;

            if (existing == null)
            {
                var created = new Candidate
                {
                    FullName = vm.FullName,
                    Position = vm.Position,
                    Party = vm.Party,
                    Bio = vm.Bio,
                    PhotoUrl = photo,
                    IntegrityStatus = vm.IntegrityStatus,
                    IntegritySourceUrl = sourceUrl,
                    VerifiedOn = verified,
                    CandidatePlatforms = tagIds.Select(t => new CandidatePlatform { PlatformId = t }).ToList()
                };
                _context.Candidates.Add(created);
                await _context.SaveChangesAsync();

                RecordAudit("CreateCandidate", "Candidate", created.Id.ToString(), $"Created candidate: {created.FullName}");
                await _context.SaveChangesAsync();

                Toast($"Created candidate {created.FullName}.");
                return RedirectToAction(nameof(EditCandidate), new { id = created.Id });
            }

            var prevInt = AdminDisplay.NormalizeIntegrity(existing.IntegrityStatus);
            existing.FullName = vm.FullName;
            existing.Position = vm.Position;
            existing.Party = vm.Party;
            existing.Bio = vm.Bio;
            existing.PhotoUrl = photo;
            existing.IntegrityStatus = vm.IntegrityStatus;
            existing.IntegritySourceUrl = sourceUrl;
            existing.VerifiedOn = verified;

            foreach (var cp in existing.CandidatePlatforms.Where(cp => !tagIds.Contains(cp.PlatformId)).ToList())
                _context.CandidatePlatforms.Remove(cp);
            var have = existing.CandidatePlatforms.Select(cp => cp.PlatformId).ToHashSet();
            foreach (var t in tagIds.Where(t => !have.Contains(t)))
                _context.CandidatePlatforms.Add(new CandidatePlatform { CandidateId = existing.Id, PlatformId = t });

            RecordAudit("EditCandidate", "Candidate", existing.Id.ToString(),
                $"Updated candidate details: {existing.FullName}" +
                (prevInt != vm.IntegrityStatus ? $" (integrity → {AdminDisplay.IntegrityLabel(vm.IntegrityStatus)})" : ""));
            await _context.SaveChangesAsync();

            Toast("Saved candidate details.");
            return RedirectToAction(nameof(EditCandidate), new { id = existing.Id, tab = "details" });
        }

        // POST: /Admin/AddPromise
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddPromise(int id, string? text, string? sourceUrl)
        {
            var candidate = await _context.Candidates.FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);
            if (candidate == null) return NotFound();

            var desc = (text ?? string.Empty).Trim();
            var url = (sourceUrl ?? string.Empty).Trim();

            if (desc.Length == 0)
            {
                Toast("Promise text is required.", "danger");
                return RedirectToAction(nameof(EditCandidate), new { id, tab = "promises" });
            }

            if (url.Length > 0 && !IsHttpUrl(url))
            {
                Toast("Source URL must be a valid http:// or https:// URL.", "danger");
                return RedirectToAction(nameof(EditCandidate), new { id, tab = "promises" });
            }

            var promise = new Promise
            {
                CandidateId = id,
                Description = desc,
                SourceUrl = url.Length == 0 ? null : url,
                Status = PromiseStatus.Pending
            };

            _context.Promises.Add(promise);
            await _context.SaveChangesAsync();

            RecordAudit("AddPromise", "Promise", promise.Id.ToString(),
                $"Added promise for {candidate.FullName}: \"{desc}\"");
            await _context.SaveChangesAsync();

            Toast("Promise added.");
            return RedirectToAction(nameof(EditCandidate), new { id, tab = "promises" });
        }

        // POST: /Admin/EditPromise
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditPromise(int id, int promiseId, string? text, string? sourceUrl)
        {
            var promise = await _context.Promises
                .Include(p => p.Candidate)
                .FirstOrDefaultAsync(p => p.Id == promiseId && p.CandidateId == id && !p.IsDeleted);
            if (promise == null) return NotFound();

            var desc = (text ?? string.Empty).Trim();
            var url = (sourceUrl ?? string.Empty).Trim();

            if (desc.Length == 0)
            {
                Toast("Promise text is required.", "danger");
                return RedirectToAction(nameof(EditCandidate), new { id, tab = "promises", editPromise = promiseId });
            }

            if (url.Length > 0 && !IsHttpUrl(url))
            {
                Toast("Source URL must be a valid http:// or https:// URL.", "danger");
                return RedirectToAction(nameof(EditCandidate), new { id, tab = "promises", editPromise = promiseId });
            }

            promise.Description = desc;
            promise.SourceUrl = url.Length == 0 ? null : url;

            RecordAudit("EditPromise", "Promise", promise.Id.ToString(),
                $"Edited promise for {promise.Candidate.FullName}: \"{desc}\"");
            await _context.SaveChangesAsync();

            Toast("Promise updated.");
            return RedirectToAction(nameof(EditCandidate), new { id, tab = "promises" });
        }

        // POST: /Admin/DeletePromise
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeletePromise(int id, int promiseId)
        {
            var promise = await _context.Promises
                .Include(p => p.Candidate)
                .FirstOrDefaultAsync(p => p.Id == promiseId && p.CandidateId == id && !p.IsDeleted);
            if (promise == null) return NotFound();

            promise.IsDeleted = true;
            RecordAudit("DeletePromise", "Promise", promise.Id.ToString(),
                $"Deleted promise for {promise.Candidate.FullName}: \"{promise.Description}\"");
            await _context.SaveChangesAsync();

            Toast("Promise deleted.", "danger");
            return RedirectToAction(nameof(EditCandidate), new { id, tab = "promises" });
        }

        // POST: /Admin/SaveIntegrity
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveIntegrity(
            int id, string? status, string? sourceUrl, DateTime? verifiedOn, string? notes)
        {
            var candidate = await _context.Candidates.FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);
            if (candidate == null) return NotFound();

            var normStatus = AdminDisplay.NormalizeIntegrity(status);
            var url = (sourceUrl ?? string.Empty).Trim();
            var cleanNotes = (notes ?? string.Empty).Trim();
            var today = DateTime.Now.Date;
            var needsSrc = normStatus != AdminDisplay.NotReviewed;

            if (needsSrc)
            {
                if (url.Length == 0 || !IsHttpUrl(url))
                {
                    Toast("A valid http:// or https:// Source URL is required for this integrity status.", "danger");
                    return RedirectToAction(nameof(EditCandidate), new { id, tab = "integrity" });
                }
                if (verifiedOn == null || verifiedOn.Value.Date > today)
                {
                    Toast("Verified on date is required and cannot be in the future.", "danger");
                    return RedirectToAction(nameof(EditCandidate), new { id, tab = "integrity" });
                }
            }

            candidate.IntegrityStatus = normStatus;
            candidate.IntegritySourceUrl = needsSrc ? url : null;
            candidate.VerifiedOn = needsSrc ? verifiedOn?.Date : null;
            candidate.IntegrityNotes = cleanNotes.Length == 0 ? null : cleanNotes;

            RecordAudit("SaveIntegrity", "Candidate", candidate.Id.ToString(),
                $"Updated integrity for {candidate.FullName} → {AdminDisplay.IntegrityLabel(normStatus)}");
            await _context.SaveChangesAsync();

            Toast("Saved integrity record.");
            return RedirectToAction(nameof(EditCandidate), new { id, tab = "integrity" });
        }

        // POST: /Admin/ToggleDeleteCandidate/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleDeleteCandidate(int id)
        {
            var candidate = await _context.Candidates.FindAsync(id);
            if (candidate == null) return NotFound();

            candidate.IsDeleted = !candidate.IsDeleted;
            RecordAudit(
                candidate.IsDeleted ? "ArchiveCandidate" : "RestoreCandidate",
                "Candidate",
                candidate.Id.ToString(),
                $"{candidate.FullName} IsDeleted={candidate.IsDeleted}");
            await _context.SaveChangesAsync();

            TempData["Success"] = candidate.IsDeleted
                ? $"{candidate.FullName} was soft-deleted (archived)."
                : $"{candidate.FullName} was restored.";
            return RedirectToAction(nameof(Index));
        }

        // --- TASK #46: CSV / JSON Bulk Candidate Import with Row Validation ---

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkImportCandidates(IFormFile? importFile)
        {
            if (importFile == null || importFile.Length == 0)
            {
                TempData["Error"] = "Please select a non-empty .csv or .json file.";
                return RedirectToAction(nameof(Index));
            }

            var extension = Path.GetExtension(importFile.FileName).ToLowerInvariant();
            if (extension != ".csv" && extension != ".json")
            {
                TempData["Error"] = "Invalid file type. Only .csv and .json files are supported.";
                return RedirectToAction(nameof(Index));
            }

            var rows = new List<CandidateImportRow>();
            var rowErrors = new List<string>();

            using var reader = new StreamReader(importFile.OpenReadStream());
            var content = await reader.ReadToEndAsync();

            if (extension == ".json")
            {
                try
                {
                    var parsed = JsonSerializer.Deserialize<List<CandidateImportRow>>(
                        content,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                    if (parsed == null || parsed.Count == 0)
                    {
                        TempData["Error"] = "JSON file contained no candidate records.";
                        return RedirectToAction(nameof(Index));
                    }

                    for (int i = 0; i < parsed.Count; i++)
                    {
                        parsed[i].RowNumber = i + 1;
                        rows.Add(parsed[i]);
                    }
                }
                catch (JsonException ex)
                {
                    TempData["Error"] = $"Invalid JSON format: {ex.Message}";
                    return RedirectToAction(nameof(Index));
                }
            }
            else
            {
                // Expected CSV columns: FullName,Position,Party,Bio,PhotoUrl,IntegrityStatus
                var lines = content.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 1; i < lines.Length; i++) // Skip header row
                {
                    var cols = SplitCsvLine(lines[i]);
                    if (cols.Length < 2)
                    {
                        rowErrors.Add($"Row {i + 1}: Missing required columns (FullName, Position).");
                        continue;
                    }

                    rows.Add(new CandidateImportRow
                    {
                        RowNumber = i + 1,
                        FullName = cols[0].Trim(),
                        Position = cols[1].Trim(),
                        Party = cols.Length > 2 ? cols[2].Trim() : string.Empty,
                        Bio = cols.Length > 3 ? cols[3].Trim() : string.Empty,
                        PhotoUrl = cols.Length > 4 ? cols[4].Trim() : null,
                        IntegrityStatus = cols.Length > 5 ? cols[5].Trim() : null
                    });
                }
            }

            var existingNames = await _context.Candidates
                .Select(c => c.FullName.ToLower())
                .ToListAsync();
            var existingSet = new HashSet<string>(existingNames);
            var validCandidates = new List<Candidate>();

            foreach (var row in rows)
            {
                if (string.IsNullOrWhiteSpace(row.FullName))
                {
                    rowErrors.Add($"Row {row.RowNumber}: FullName is required.");
                    continue;
                }

                if (!Enum.TryParse<Position>(row.Position, ignoreCase: true, out var parsedPosition))
                {
                    rowErrors.Add($"Row {row.RowNumber} ({row.FullName}): Invalid Position '{row.Position}'. Use President, VicePresident, or Senator.");
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(row.PhotoUrl) && !Uri.TryCreate(row.PhotoUrl, UriKind.Absolute, out _))
                {
                    rowErrors.Add($"Row {row.RowNumber} ({row.FullName}): PhotoUrl must be a valid URL.");
                    continue;
                }

                if (existingSet.Contains(row.FullName.ToLower()))
                {
                    rowErrors.Add($"Row {row.RowNumber} ({row.FullName}): Duplicate candidate already exists.");
                    continue;
                }

                existingSet.Add(row.FullName.ToLower());
                validCandidates.Add(new Candidate
                {
                    FullName = row.FullName,
                    Position = parsedPosition,
                    Party = string.IsNullOrWhiteSpace(row.Party) ? "Independent" : row.Party,
                    Bio = row.Bio ?? string.Empty,
                    PhotoUrl = string.IsNullOrWhiteSpace(row.PhotoUrl) ? null : row.PhotoUrl,
                    IntegrityStatus = string.IsNullOrWhiteSpace(row.IntegrityStatus) ? null : row.IntegrityStatus
                });
            }

            if (validCandidates.Count > 0)
            {
                _context.Candidates.AddRange(validCandidates);
                RecordAudit(
                    "BulkImportCandidates",
                    "Candidate",
                    null,
                    $"Imported {validCandidates.Count} candidates from {importFile.FileName} ({rowErrors.Count} skipped)");
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Imported {validCandidates.Count} candidate(s) successfully.";
            }

            if (rowErrors.Count > 0)
            {
                TempData["ImportErrors"] = string.Join(" | ", rowErrors.Take(10));
            }

            return RedirectToAction(nameof(Index));
        }

        private static string[] SplitCsvLine(string line)
        {
            var values = new List<string>();
            bool inQuotes = false;
            var current = new System.Text.StringBuilder();

            foreach (char ch in line)
            {
                if (ch == '"')
                {
                    inQuotes = !inQuotes;
                }
                else if (ch == ',' && !inQuotes)
                {
                    values.Add(current.ToString());
                    current.Clear();
                }
                else
                {
                    current.Append(ch);
                }
            }
            values.Add(current.ToString());
            return values.ToArray();
        }

        private class CandidateImportRow
        {
            public int RowNumber { get; set; }
            public string FullName { get; set; } = string.Empty;
            public string Position { get; set; } = string.Empty;
            public string? Party { get; set; }
            public string? Bio { get; set; }
            public string? PhotoUrl { get; set; }
            public string? IntegrityStatus { get; set; }
        }
    }
}