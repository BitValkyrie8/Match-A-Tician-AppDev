namespace MatchATician.Models
{
    public class SampleBallotViewModel
    {
        public string SlateTitle { get; set; } = "My 2026 Sample Ballot";
        public string VoterName { get; set; } = string.Empty;
        public DateTime GeneratedAt { get; set; } = DateTime.Now;
        public SlateStatus Status { get; set; } = SlateStatus.Draft;
        public int? SlateId { get; set; }
        public bool IsComplete => Status == SlateStatus.Complete;

        public int PresidentCount { get; set; }
        public int PresidentMax { get; set; } = 1;

        public int VicePresidentCount { get; set; }
        public int VicePresidentMax { get; set; } = 1;

        public int SenatorCount { get; set; }
        public int SenatorMax { get; set; } = 12;

        public int TotalPicked => PresidentCount + VicePresidentCount + SenatorCount;
        public int TotalCapacity => PresidentMax + VicePresidentMax + SenatorMax;
        public bool HasAnyPicks => TotalPicked > 0;
        public bool IsFullBallot =>
            PresidentCount == PresidentMax &&
            VicePresidentCount == VicePresidentMax &&
            SenatorCount == SenatorMax;

        public List<SampleBallotSectionViewModel> Sections { get; set; } = new();
        public string? ShareToken { get; set; }
        public string? ShareUrl { get; set; }
        public bool IsReadOnlySharedView { get; set; }
    }

    public class SampleBallotSectionViewModel
    {
        public Position Position { get; set; }
        public string Heading { get; set; } = string.Empty;
        public string Instruction { get; set; } = string.Empty;
        public int SelectedCount { get; set; }
        public int MaxAllowed { get; set; }
        public int RemainingSlots => Math.Max(0, MaxAllowed - SelectedCount);
        public List<SampleBallotPickViewModel> Picks { get; set; } = new();
    }

    public class SampleBallotPickViewModel
    {
        public int SlotNumber { get; set; }
        public int CandidateId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Party { get; set; } = "Independent";
        public string PositionLabel { get; set; } = string.Empty;
        public string PhotoUrl { get; set; } = string.Empty;
        public string IntegrityStatus { get; set; } = "Unverified";
        public List<string> Platforms { get; set; } = new();
    }
}
