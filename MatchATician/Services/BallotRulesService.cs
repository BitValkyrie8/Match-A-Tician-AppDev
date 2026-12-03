namespace MatchATician.Services
{
    public enum BallotPosition
    {
        President,
        VicePresident,
        Senator
    }

    public record BallotPickItem(
        int CandidateId,
        string Name,
        string Party,
        BallotPosition Position);

    public record SlotCounts(int Pres, int Vp, int Sen);

    public class BallotEvaluationResult
    {
        public bool IsAllowed { get; init; }
        public bool IsDuplicate { get; init; }
        public bool RequiresReplacement { get; init; }
        public string? ErrorMessage { get; init; }
        public BallotPosition Position { get; init; }
        public int MaxAllowed { get; init; }
        public IReadOnlyList<BallotPickItem> ExistingPicks { get; init; } = Array.Empty<BallotPickItem>();
    }

    public interface IBallotRulesService
    {
        int GetMaxAllowed(BallotPosition position);
        SlotCounts GetSlotCounts(IEnumerable<BallotPickItem> currentPicks);
        BallotEvaluationResult EvaluateMatch(
            IEnumerable<BallotPickItem> currentPicks,
            BallotPickItem candidateToAdd,
            int? replaceCandidateId = null);
    }

    public class BallotRulesService : IBallotRulesService
    {
        public int GetMaxAllowed(BallotPosition position) => position switch
        {
            BallotPosition.President => 1,
            BallotPosition.VicePresident => 1,
            BallotPosition.Senator => 12,
            _ => throw new ArgumentOutOfRangeException(nameof(position), position, "Unsupported ballot position.")
        };

        public SlotCounts GetSlotCounts(IEnumerable<BallotPickItem> currentPicks)
        {
            var picks = currentPicks.ToList();
            return new SlotCounts(
                Pres: picks.Count(p => p.Position == BallotPosition.President),
                Vp: picks.Count(p => p.Position == BallotPosition.VicePresident),
                Sen: picks.Count(p => p.Position == BallotPosition.Senator)
            );
        }

        public BallotEvaluationResult EvaluateMatch(
            IEnumerable<BallotPickItem> currentPicks,
            BallotPickItem candidateToAdd,
            int? replaceCandidateId = null)
        {
            var picks = currentPicks.ToList();
            int maxAllowed = GetMaxAllowed(candidateToAdd.Position);

            // 1. Block duplicate picks of the exact same candidate
            if (picks.Any(p => p.CandidateId == candidateToAdd.CandidateId))
            {
                return new BallotEvaluationResult
                {
                    IsAllowed = false,
                    IsDuplicate = true,
                    RequiresReplacement = false,
                    Position = candidateToAdd.Position,
                    MaxAllowed = maxAllowed,
                    ErrorMessage = $"{candidateToAdd.Name} is already in your ballot."
                };
            }

            var existingForPosition = picks
                .Where(p => p.Position == candidateToAdd.Position)
                .ToList();

            // 2. If user is explicitly replacing an existing pick in the same position
            if (replaceCandidateId.HasValue)
            {
                bool targetExists = existingForPosition.Any(p => p.CandidateId == replaceCandidateId.Value);
                if (!targetExists)
                {
                    return new BallotEvaluationResult
                    {
                        IsAllowed = false,
                        IsDuplicate = false,
                        RequiresReplacement = false,
                        Position = candidateToAdd.Position,
                        MaxAllowed = maxAllowed,
                        ExistingPicks = existingForPosition,
                        ErrorMessage = "The selected candidate to replace is not in this ballot slot."
                    };
                }

                return new BallotEvaluationResult
                {
                    IsAllowed = true,
                    Position = candidateToAdd.Position,
                    MaxAllowed = maxAllowed
                };
            }

            // 3. Check if the position slot is already full (1 Pres, 1 VP, 12 Senators)
            if (existingForPosition.Count >= maxAllowed)
            {
                return new BallotEvaluationResult
                {
                    IsAllowed = false,
                    IsDuplicate = false,
                    RequiresReplacement = true,
                    Position = candidateToAdd.Position,
                    MaxAllowed = maxAllowed,
                    ExistingPicks = existingForPosition,
                    ErrorMessage = $"You can only select {maxAllowed} {candidateToAdd.Position} candidate(s). Choose an existing pick to replace."
                };
            }

            // 4. Slot is available
            return new BallotEvaluationResult
            {
                IsAllowed = true,
                Position = candidateToAdd.Position,
                MaxAllowed = maxAllowed
            };
        }
    }
}