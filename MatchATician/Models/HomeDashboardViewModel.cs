using System.Collections.Generic;

namespace MatchATician.Models
{
    public class HomeDashboardViewModel
    {
        public bool IsAuthenticated { get; set; }
        public string DisplayName { get; set; } = "Voter";

        public int PresidentCount { get; set; }
        public int VicePresidentCount { get; set; }
        public int SenatorCount { get; set; }

        public string? SelectedPresidentName { get; set; }
        public string? SelectedVicePresidentName { get; set; }
        public List<string> SelectedSenatorNames { get; set; } = new();

        public string BallotStatusLabel { get; set; } = "Draft";

        public int TotalSelected => PresidentCount + VicePresidentCount + SenatorCount;
        public int TotalSeats => 14;
    }
}