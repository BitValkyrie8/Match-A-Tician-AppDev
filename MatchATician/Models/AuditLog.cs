using System.ComponentModel.DataAnnotations;

namespace MatchATician.Models
{
    public class AuditLog
    {
        public int Id { get; set; }

        [Required]
        public string AdminUserId { get; set; } = string.Empty;

        [Required]
        public string AdminEmail { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string Action { get; set; } = string.Empty; // e.g., "CreateCandidate", "BulkImport", "ToggleWinner"

        [Required]
        [MaxLength(100)]
        public string EntityType { get; set; } = string.Empty; // e.g., "Candidate", "Promise", "SystemSetting"

        public string? EntityId { get; set; }

        [MaxLength(500)]
        public string Details { get; set; } = string.Empty;

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}