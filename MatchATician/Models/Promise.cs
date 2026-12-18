using System.ComponentModel.DataAnnotations;

namespace MatchATician.Models
{
    public class Promise
    {
        public int Id { get; set; }

        public int CandidateId { get; set; }
        public Candidate Candidate { get; set; } = null!;

        [Required]
        public string Description { get; set; } = string.Empty;

        public PromiseStatus Status { get; set; } = PromiseStatus.Pending;

        public string? SourceUrl { get; set; }

        public string? EvidenceUrl { get; set; }

        public DateTime? StatusDate { get; set; }
        public bool IsDeleted { get; set; }

        public ICollection<PromiseHistory> History { get; set; } = new List<PromiseHistory>();
    }
}
