using System.ComponentModel.DataAnnotations;

namespace MatchATician.Models
{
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
    }
}