using System.ComponentModel.DataAnnotations;

namespace MatchATician.Models
{
    public class PromiseHistory
    {
        public int Id { get; set; }

        public int PromiseId { get; set; }
        public Promise Promise { get; set; } = null!;

        public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;

        [Required]
        public string AdminEmail { get; set; } = string.Empty;

        public PromiseStatus OldStatus { get; set; }
        public PromiseStatus NewStatus { get; set; }
        public DateTime? StatusDate { get; set; }
        public string? EvidenceUrl { get; set; }
    }
}