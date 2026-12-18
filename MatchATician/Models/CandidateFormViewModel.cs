using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MatchATician.Models
{
    public class CandidateFormViewModel
    {
        public int? Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public Position Position { get; set; }
        public string? Party { get; set; } = "Independent";
        public string? Bio { get; set; }
        public string? PhotoUrl { get; set; }
        public string IntegrityStatus { get; set; } = AdminDisplay.NotReviewed;
        public string? IntegritySourceUrl { get; set; }
        public DateTime? VerifiedOn { get; set; }
        public string? IntegrityNotes { get; set; }
        public List<int> SelectedPlatformIds { get; set; } = new();

        [BindNever] public string Tab { get; set; } = "details";
        [BindNever] public string? Error { get; set; }
        [BindNever] public int? EditPromiseId { get; set; }
        [BindNever] public DateTime Today { get; set; } = DateTime.Now.Date;
        [BindNever] public List<Platform> Tags { get; set; } = new();
        [BindNever] public List<Promise> Promises { get; set; } = new();
    }
}