using System.ComponentModel.DataAnnotations;

namespace MatchATician.Models
{
    public class Platform
    {
        public int Id { get; set; }

        [Required]
        public string Name { get; set; } = string.Empty;

        // Navigation property back to the join table
        public ICollection<CandidatePlatform> CandidatePlatforms { get; set; } = new List<CandidatePlatform>();

        public bool IsDeleted { get; set; }
    }
}