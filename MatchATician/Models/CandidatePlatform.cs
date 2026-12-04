namespace MatchATician.Models
{
    public class CandidatePlatform
    {
        public int CandidateId { get; set; }
        public Candidate Candidate { get; set; } = null!;

        public int PlatformId { get; set; }
        public Platform Platform { get; set; } = null!;
    }
}