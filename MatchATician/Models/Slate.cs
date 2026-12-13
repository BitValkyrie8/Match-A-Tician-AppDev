using System.ComponentModel.DataAnnotations;

namespace MatchATician.Models
{
    public class Slate
    {
        public int Id { get; set; }

        [Required]
        public string Title { get; set; } = string.Empty;

        // Links to ASP.NET Identity User ID
        [Required]
        public string UserId { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public SlateStatus Status { get; set; } = SlateStatus.Draft;

        [MaxLength(64)]
        public string? ShareToken { get; set; }

        public ICollection<SlatePick> SlatePicks { get; set; } = new List<SlatePick>();
    }
}