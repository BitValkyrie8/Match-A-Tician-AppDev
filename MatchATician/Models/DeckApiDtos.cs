using System.ComponentModel.DataAnnotations;

namespace MatchATician.Models
{
    public class DeckDecisionRequest
    {
        [Required]
        public int CandidateId { get; set; }

        [Required]
        public string Decision { get; set; } = string.Empty; // "Match" or "Pass"

        public int? ReplaceCandidateId { get; set; }
    }

    public class DeckCandidateDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Position { get; set; } = string.Empty;
        public string Party { get; set; } = string.Empty;
        public string Bio { get; set; } = string.Empty;
        public string PhotoUrl { get; set; } = string.Empty;
        public List<string> Platforms { get; set; } = new();
        public string IntegrityShort { get; set; } = string.Empty;
        public string? IntegritySourceUrl { get; set; }
        public int PlatformMatchCount { get; set; }
        public int VerifiedCredentialCount { get; set; }
        public bool IsInBallot { get; set; }
    }

    public class CandidateProfileDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Position { get; set; } = string.Empty;
        public string Party { get; set; } = string.Empty;
        public string Bio { get; set; } = string.Empty;
        public string PhotoUrl { get; set; } = string.Empty;
        public List<string> Platforms { get; set; } = new();
        public string IntegrityStatus { get; set; } = string.Empty;
        public string? IntegritySourceUrl { get; set; }
        public DateTime? VerifiedOn { get; set; }
        public List<CandidateCredentialDto> Credentials { get; set; } = new();
        public List<CandidatePromiseDto> Promises { get; set; } = new();
    }

    public class CandidateCredentialDto
    {
        public string Title { get; set; } = string.Empty;
        public string? SourceUrl { get; set; }
        public DateTime? VerifiedOn { get; set; }
    }

    public class CandidatePromiseDto
    {
        public string Description { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string? SourceUrl { get; set; }
        public string? EvidenceUrl { get; set; }
        public DateTime? StatusDate { get; set; }
    }

    public class ExistingPickDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Party { get; set; } = string.Empty;
    }
}
