using System.ComponentModel.DataAnnotations;

namespace MatchATician.Models;

public class Credential
{
    public int Id { get; set; }

    public int CandidateId { get; set; }
    public Candidate Candidate { get; set; } = null!;

    [Required, StringLength(200)]
    public string Title { get; set; } = string.Empty;

    [StringLength(2048)]
    public string? SourceUrl { get; set; }

    public DateTime? VerifiedOn { get; set; }
}
