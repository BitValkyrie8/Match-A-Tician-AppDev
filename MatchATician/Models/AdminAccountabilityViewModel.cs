namespace MatchATician.Models
{
    public class AdminAccountabilityViewModel
    {
        public bool ModeActive { get; set; }
        public string? Pos { get; set; }
        public bool ShowAll { get; set; }
        public int? OpenCandidateId { get; set; }
        public DateTime Today { get; set; } = DateTime.Now.Date;
        public List<Candidate> WinnerRows { get; set; } = new();
        public List<Candidate> Tracker { get; set; } = new();
    }
}