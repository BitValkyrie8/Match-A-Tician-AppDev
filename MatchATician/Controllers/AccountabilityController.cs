using System.Security.Claims;
using MatchATician.Data;
using MatchATician.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MatchATician.Controllers
{
    public class AccountabilityController : Controller
    {
        private readonly ApplicationDbContext _db;

        public AccountabilityController(ApplicationDbContext db)
        {
            _db = db;
        }

        // GET /Accountability?status=All|Pending|InProgress|Fulfilled&position=All|President|VicePresident|Senator&search=
        [HttpGet("Accountability")]
        public async Task<IActionResult> Index(
            [FromQuery] string? status = "All",
            [FromQuery] string? position = "All",
            [FromQuery] string? search = null)
        {
            var modeSetting = await _db.SystemSettings
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Key == "AccountabilityMode");

            bool isModeActive = string.Equals(modeSetting?.Value, "true", StringComparison.OrdinalIgnoreCase);

            string normalizedStatus = NormalizeStatusFilter(status);
            string normalizedPosition = NormalizePositionFilter(position);
            string? normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

            var viewModel = new AccountabilityDashboardViewModel
            {
                IsAccountabilityModeActive = isModeActive,
                SelectedStatus = normalizedStatus,
                SelectedPosition = normalizedPosition,
                SearchQuery = normalizedSearch
            };

            if (!isModeActive)
            {
                return View(viewModel);
            }

            var winners = await _db.Candidates
                .AsNoTracking()
                .Where(c => !c.IsDeleted && c.IsWinner)
                .Include(c => c.Promises.Where(p => !p.IsDeleted))
                .OrderBy(c => c.Position)
                .ThenBy(c => c.FullName)
                .ThenBy(c => c.Id)
                .ToListAsync();

            var allPromises = winners.SelectMany(w => w.Promises).ToList();

            viewModel.TotalWinnersCount = winners.Count;
            viewModel.TotalPromisesCount = allPromises.Count;
            viewModel.PendingCount = allPromises.Count(p => p.Status == PromiseStatus.Pending);
            viewModel.InProgressCount = allPromises.Count(p => p.Status == PromiseStatus.InProgress);
            viewModel.FulfilledCount = allPromises.Count(p => p.Status == PromiseStatus.Fulfilled);

            // Load logged-in user's private feedback from SQL Server
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var userFeedbackByCandidate = new Dictionary<int, VoterFeedback>();

            if (!string.IsNullOrEmpty(userId))
            {
                var feedbacks = await _db.VoterFeedbacks
                    .AsNoTracking()
                    .Where(f => f.UserId == userId)
                    .ToListAsync();

                userFeedbackByCandidate = feedbacks
                    .GroupBy(f => f.CandidateId)
                    .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.CreatedAt).First());

                if (userFeedbackByCandidate.Count > 0)
                {
                    ViewBag.AveragePrivateRating = userFeedbackByCandidate.Values.Average(f => f.Rating);
                }
            }

            ViewBag.UserFeedback = userFeedbackByCandidate;

            bool filterByStatus = Enum.TryParse<PromiseStatus>(normalizedStatus, ignoreCase: true, out var targetStatus);
            bool filterByPosition = Enum.TryParse<Position>(normalizedPosition, ignoreCase: true, out var targetPosition);

            var filteredWinners = winners
                .Where(c => !filterByPosition || c.Position == targetPosition)
                .Where(c => normalizedSearch == null ||
                    c.FullName.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrWhiteSpace(c.Party) && c.Party.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase)));

            var groups = new List<CandidateAccountabilityGroupViewModel>();

            foreach (var candidate in filteredWinners)
            {
                var orderedPromises = candidate.Promises
                    .OrderBy(p => p.Id)
                    .ToList();

                var visiblePromises = filterByStatus
                    ? orderedPromises.Where(p => p.Status == targetStatus).ToList()
                    : orderedPromises;

                if (filterByStatus && visiblePromises.Count == 0)
                {
                    continue;
                }

                groups.Add(new CandidateAccountabilityGroupViewModel
                {
                    CandidateId = candidate.Id,
                    FullName = candidate.FullName,
                    Position = candidate.Position,
                    PositionLabel = FormatPositionLabel(candidate.Position),
                    Party = string.IsNullOrWhiteSpace(candidate.Party) ? "Independent" : candidate.Party,
                    PhotoUrl = candidate.PhotoUrl ?? string.Empty,
                    IntegrityStatus = string.IsNullOrWhiteSpace(candidate.IntegrityStatus) ? "Unverified" : candidate.IntegrityStatus,
                    IntegritySourceUrl = candidate.IntegritySourceUrl,
                    TotalPromisesCount = orderedPromises.Count,
                    PendingCount = orderedPromises.Count(p => p.Status == PromiseStatus.Pending),
                    InProgressCount = orderedPromises.Count(p => p.Status == PromiseStatus.InProgress),
                    FulfilledCount = orderedPromises.Count(p => p.Status == PromiseStatus.Fulfilled),
                    Promises = visiblePromises.Select(p => new AccountabilityPromiseItemViewModel
                    {
                        Id = p.Id,
                        Description = p.Description,
                        Status = p.Status,
                        StatusLabel = FormatStatusLabel(p.Status),
                        BadgeCssClass = GetStatusBadgeClass(p.Status),
                        EvidenceUrl = p.EvidenceUrl
                    }).ToList()
                });
            }

            viewModel.CandidateGroups = groups;
            return View(viewModel);
        }

        // POST /Accountability/SaveFeedback
        [HttpPost("Accountability/SaveFeedback")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveFeedback(int candidateId, int rating, string? notes)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Account");
            }

            bool candidateExists = await _db.Candidates.AnyAsync(c => c.Id == candidateId && !c.IsDeleted);
            if (!candidateExists)
            {
                TempData["FeedbackError"] = "Candidate not found.";
                return RedirectToAction(nameof(Index));
            }

            int safeRating = Math.Clamp(rating, 1, 5);
            string? trimmedNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

            var existing = await _db.VoterFeedbacks
                .FirstOrDefaultAsync(f => f.UserId == userId && f.CandidateId == candidateId);

            if (existing != null)
            {
                existing.Rating = safeRating;
                existing.Notes = trimmedNotes;
                existing.CreatedAt = DateTime.UtcNow;
            }
            else
            {
                _db.VoterFeedbacks.Add(new VoterFeedback
                {
                    CandidateId = candidateId,
                    UserId = userId,
                    Rating = safeRating,
                    Notes = trimmedNotes,
                    CreatedAt = DateTime.UtcNow
                });
            }

            await _db.SaveChangesAsync();

            TempData["FeedbackSuccess"] = $"Saved your {safeRating}★ private feedback!";
            return RedirectToAction(nameof(Index));
        }

        private static string NormalizeStatusFilter(string? status)
        {
            if (string.IsNullOrWhiteSpace(status) || status.Equals("All", StringComparison.OrdinalIgnoreCase))
                return "All";

            return Enum.TryParse<PromiseStatus>(status.Trim(), ignoreCase: true, out var parsed)
                ? parsed.ToString()
                : "All";
        }

        private static string NormalizePositionFilter(string? position)
        {
            if (string.IsNullOrWhiteSpace(position) || position.Equals("All", StringComparison.OrdinalIgnoreCase))
                return "All";

            return Enum.TryParse<Position>(position.Trim(), ignoreCase: true, out var parsed)
                ? parsed.ToString()
                : "All";
        }

        private static string FormatPositionLabel(Position position) => position switch
        {
            Position.President => "President",
            Position.VicePresident => "Vice President",
            Position.Senator => "Senator",
            _ => position.ToString()
        };

        private static string FormatStatusLabel(PromiseStatus status) => status switch
        {
            PromiseStatus.Pending => "Pending",
            PromiseStatus.InProgress => "In Progress",
            PromiseStatus.Fulfilled => "Fulfilled",
            _ => status.ToString()
        };

        private static string GetStatusBadgeClass(PromiseStatus status) => status switch
        {
            PromiseStatus.Fulfilled => "bg-success",
            PromiseStatus.InProgress => "bg-warning text-dark",
            PromiseStatus.Pending => "bg-secondary",
            _ => "bg-secondary"
        };
    }
}