using MatchATician.Services;

namespace MatchATician.Tests
{
    public class BallotRulesServiceTests
    {
        private readonly BallotRulesService _service = new();

        [Fact]
        public void EvaluateMatch_EmptyBallot_AllowsPresident()
        {
            var currentPicks = new List<BallotPickItem>();
            var candidate = new BallotPickItem(1, "Maria Santos", "Bagong Bayan", BallotPosition.President);

            var result = _service.EvaluateMatch(currentPicks, candidate);

            Assert.True(result.IsAllowed);
            Assert.False(result.RequiresReplacement);
            Assert.False(result.IsDuplicate);
        }

        [Fact]
        public void EvaluateMatch_SecondPresidentWithoutReplace_RequiresReplacement()
        {
            var existing = new BallotPickItem(1, "Maria Santos", "Bagong Bayan", BallotPosition.President);
            var currentPicks = new List<BallotPickItem> { existing };
            var secondPres = new BallotPickItem(2, "Ethan Benares", "Civic Coalition", BallotPosition.President);

            var result = _service.EvaluateMatch(currentPicks, secondPres);

            Assert.False(result.IsAllowed);
            Assert.True(result.RequiresReplacement);
            Assert.Equal(1, result.MaxAllowed);
            Assert.Single(result.ExistingPicks);
            Assert.Equal(1, result.ExistingPicks[0].CandidateId);
        }

        [Fact]
        public void EvaluateMatch_SecondPresidentWithValidReplace_AllowsMatch()
        {
            var existing = new BallotPickItem(1, "Maria Santos", "Bagong Bayan", BallotPosition.President);
            var currentPicks = new List<BallotPickItem> { existing };
            var secondPres = new BallotPickItem(2, "Ethan Benares", "Civic Coalition", BallotPosition.President);

            var result = _service.EvaluateMatch(currentPicks, secondPres, replaceCandidateId: 1);

            Assert.True(result.IsAllowed);
            Assert.False(result.RequiresReplacement);
        }

        [Fact]
        public void EvaluateMatch_SecondVicePresidentWithoutReplace_RequiresReplacement()
        {
            var existingVp = new BallotPickItem(10, "Clara Reyes", "Unity Party", BallotPosition.VicePresident);
            var currentPicks = new List<BallotPickItem> { existingVp };
            var secondVp = new BallotPickItem(11, "Marco Cruz", "Reform Bloc", BallotPosition.VicePresident);

            var result = _service.EvaluateMatch(currentPicks, secondVp);

            Assert.False(result.IsAllowed);
            Assert.True(result.RequiresReplacement);
            Assert.Equal(1, result.MaxAllowed);
        }

        [Fact]
        public void EvaluateMatch_UpToTwelveSenators_AllowsAllTwelve()
        {
            var currentPicks = Enumerable.Range(1, 11)
                .Select(i => new BallotPickItem(100 + i, $"Senator {i}", "Party A", BallotPosition.Senator))
                .ToList();

            var twelfthSenator = new BallotPickItem(112, "Senator 12", "Party A", BallotPosition.Senator);

            var result = _service.EvaluateMatch(currentPicks, twelfthSenator);

            Assert.True(result.IsAllowed);
            Assert.False(result.RequiresReplacement);
        }

        [Fact]
        public void EvaluateMatch_ThirteenthSenatorWithoutReplace_RequiresReplacementWithAllTwelve()
        {
            var currentPicks = Enumerable.Range(1, 12)
                .Select(i => new BallotPickItem(100 + i, $"Senator {i}", "Party A", BallotPosition.Senator))
                .ToList();

            var thirteenthSenator = new BallotPickItem(113, "Senator 13", "Party B", BallotPosition.Senator);

            var result = _service.EvaluateMatch(currentPicks, thirteenthSenator);

            Assert.False(result.IsAllowed);
            Assert.True(result.RequiresReplacement);
            Assert.Equal(12, result.MaxAllowed);
            Assert.Equal(12, result.ExistingPicks.Count);
        }

        [Fact]
        public void EvaluateMatch_ThirteenthSenatorWithValidReplace_AllowsMatch()
        {
            var currentPicks = Enumerable.Range(1, 12)
                .Select(i => new BallotPickItem(100 + i, $"Senator {i}", "Party A", BallotPosition.Senator))
                .ToList();

            var thirteenthSenator = new BallotPickItem(113, "Senator 13", "Party B", BallotPosition.Senator);

            var result = _service.EvaluateMatch(currentPicks, thirteenthSenator, replaceCandidateId: 105);

            Assert.True(result.IsAllowed);
            Assert.False(result.RequiresReplacement);
        }

        [Fact]
        public void EvaluateMatch_DuplicateCandidate_BlocksDuplicate()
        {
            var existing = new BallotPickItem(101, "Senator 1", "Party A", BallotPosition.Senator);
            var currentPicks = new List<BallotPickItem> { existing };

            var result = _service.EvaluateMatch(currentPicks, existing);

            Assert.False(result.IsAllowed);
            Assert.True(result.IsDuplicate);
            Assert.False(result.RequiresReplacement);
        }

        [Fact]
        public void GetSlotCounts_MixedPicks_ReturnsAccurateCounts()
        {
            var currentPicks = new List<BallotPickItem>
            {
                new(1, "Pres 1", "Party A", BallotPosition.President),
                new(101, "Sen 1", "Party A", BallotPosition.Senator),
                new(102, "Sen 2", "Party B", BallotPosition.Senator)
            };

            var counts = _service.GetSlotCounts(currentPicks);

            Assert.Equal(1, counts.Pres);
            Assert.Equal(0, counts.Vp);
            Assert.Equal(2, counts.Sen);
        }
    }
}