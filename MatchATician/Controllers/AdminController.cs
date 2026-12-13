using System.Security.Claims;
using System.Text.Json;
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

        private void RecordAudit(string action, string entityType, string? entityId, string details)
        {
            _context.AuditLogs.Add(new AuditLog
            {
                AdminUserId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown",
                AdminEmail = User.Identity?.Name ?? "unknown",
                Action = action,
                EntityType = entityType,
                EntityId = entityId,
                Details = details,
                CreatedAtUtc = DateTime.UtcNow
            });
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
            ViewBag.RecentAuditLogs = await _context.AuditLogs
                .OrderByDescending(a => a.CreatedAtUtc)
                .Take(15)
                .ToListAsync();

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

            RecordAudit("ToggleAccountabilityMode", "SystemSetting", "AccountabilityMode", $"Set to {setting.Value}");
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
            RecordAudit("ToggleWinner", "Candidate", candidate.Id.ToString(), $"{candidate.FullName} IsWinner={candidate.IsWinner}");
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

            RecordAudit("UpdatePromise", "Promise", promise.Id.ToString(), $"Status={status}, Evidence={promise.EvidenceUrl ?? "none"}");
            await _context.SaveChangesAsync();

            TempData["Success"] = "Promise status and evidence updated.";
            return RedirectToAction(nameof(Index));
        }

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
            }

            RecordAudit("CreateCandidate", "Candidate", model.Id.ToString(), $"Created {model.FullName} ({model.Position})");
            await _context.SaveChangesAsync();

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

            RecordAudit("EditCandidate", "Candidate", candidate.Id.ToString(), $"Updated {candidate.FullName}");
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