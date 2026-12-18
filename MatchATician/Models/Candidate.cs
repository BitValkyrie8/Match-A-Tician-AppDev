using System.ComponentModel.DataAnnotations;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace MatchATician.Models
{
    public class Candidate
    {
        public int Id { get; set; }

        [Required]
        public string FullName { get; set; } = string.Empty;

        public Position Position { get; set; }

        public string? Bio { get; set; }
        public string? Party { get; set; }
        public string? PhotoUrl { get; set; }
        public bool IsWinner { get; set; }
        public bool IsDeleted { get; set; }

        // Integrity fields
        public string? IntegrityStatus { get; set; }
        public string? IntegritySourceUrl { get; set; }
        public DateTime? VerifiedOn { get; set; }

        public string? IntegrityNotes { get; set; }

        // Navigation properties
        public ICollection<CandidatePlatform> CandidatePlatforms { get; set; } = new List<CandidatePlatform>();
        public ICollection<Promise> Promises { get; set; } = new List<Promise>();
        public ICollection<Credential> Credentials { get; set; } = new List<Credential>();
        public ICollection<SlatePick> SlatePicks { get; set; } = new List<SlatePick>();
        public ICollection<VoterFeedback> VoterFeedbacks { get; set; } = new List<VoterFeedback>();
    }
}
