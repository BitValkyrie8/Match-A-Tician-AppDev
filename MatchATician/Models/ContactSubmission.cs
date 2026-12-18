using System.ComponentModel.DataAnnotations;

namespace MatchATician.Models
{
    public enum InquiryStatus
    {
        New = 0,
        InReview = 1,
        Addressed = 2,
        Dismissed = 3
    }

    public class ContactSubmission
    {
        public int Id { get; set; }
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        [MaxLength(100)]
        public string Category { get; set; } = "General";

        [MaxLength(200)]
        public string? Reference { get; set; }

        [MaxLength(200)]
        public string? Name { get; set; }

        [MaxLength(200)]
        public string? Email { get; set; }

        [Required]
        public string Message { get; set; } = string.Empty;

        public string? SourceUrl { get; set; }

        // Triage & resolution tracking
        public InquiryStatus Status { get; set; } = InquiryStatus.New;

        [MaxLength(500)]
        public string? AdminNotes { get; set; }

        [MaxLength(256)]
        public string? ReviewedBy { get; set; }

        public DateTime? ReviewedAtUtc { get; set; }

        // Rate-limit key (UserId when signed in, or hashed guest key)
        [MaxLength(128)]
        public string? SubmitterKey { get; set; }
    }
}