namespace MatchATician.Models
{
    public class SlatePick
    {
        public int Id { get; set; }

        public int SlateId { get; set; }
        public Slate Slate { get; set; } = null!;

        public int CandidateId { get; set; }
        public Candidate Candidate { get; set; } = null!;
    }
}