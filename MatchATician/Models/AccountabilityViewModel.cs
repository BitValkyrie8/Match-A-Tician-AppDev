namespace MatchATician.Models
{
    public class AccountabilityDashboardViewModel
    {
        public bool IsAccountabilityModeActive { get; set; }
        public string SelectedStatus { get; set; } = "All";
        public string SelectedPosition { get; set; } = "All";
        public string? SearchQuery { get; set; }

        public int TotalWinnersCount { get; set; }
        public int TotalPromisesCount { get; set; }
        public int PendingCount { get; set; }
        public int InProgressCount { get; set; }
        public int FulfilledCount { get; set; }

        public double FulfillmentRatePercent =>
            TotalPromisesCount == 0
                ? 0
                : Math.Round((double)FulfilledCount / TotalPromisesCount * 100, 1);

        public List<CandidateAccountabilityGroupViewModel> CandidateGroups { get; set; } = new();
    }

    public class CandidateAccountabilityGroupViewModel
    {
        public int CandidateId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public Position Position { get; set; }
        public string PositionLabel { get; set; } = string.Empty;
        public string Party { get; set; } = "Independent";
        public string PhotoUrl { get; set; } = string.Empty;
        public string IntegrityStatus { get; set; } = "Unverified";
        public string? IntegritySourceUrl { get; set; }

        public int TotalPromisesCount { get; set; }
        public int PendingCount { get; set; }
        public int InProgressCount { get; set; }
        public int FulfilledCount { get; set; }

        public List<AccountabilityPromiseItemViewModel> Promises { get; set; } = new();
    }

    public class AccountabilityPromiseItemViewModel
    {
        public int Id { get; set; }
        public string Description { get; set; } = string.Empty;
        public PromiseStatus Status { get; set; }
        public string StatusLabel { get; set; } = string.Empty;
        public string BadgeCssClass { get; set; } = "bg-secondary";
        public string? EvidenceUrl { get; set; }
    }
}