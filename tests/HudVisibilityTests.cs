using PeglinBalatroScore.Core;
using Xunit;

namespace PeglinBalatroScore.Tests
{
    public class HudVisibilityTests
    {
        private static bool Show(bool showScore = true, bool suppressed = false, bool endOfRun = false,
            bool battleEnded = false, ScorePhase phase = ScorePhase.Ready, bool inBattle = true, bool scrollVisible = true)
            => HudVisibility.ShouldShow(showScore, suppressed, endOfRun, battleEnded, phase, inBattle, scrollVisible);

        [Fact]
        public void BetweenShotsInBattle_Shows() => Assert.True(Show());

        [Theory]
        [InlineData(ScorePhase.Counting)]
        [InlineData(ScorePhase.Result)]
        public void AfterTheBattle_TheLastTotalFinishesOnTheRewardScreen(ScorePhase phase)
            => Assert.True(Show(battleEnded: true, phase: phase));

        [Fact]
        public void AfterTheBattle_TheLastTotalIgnoresTheScroll()
            => Assert.True(Show(battleEnded: true, phase: ScorePhase.Result, scrollVisible: false));

        [Fact]
        public void AfterTheBattle_TheEmptyBoxDoesNotComeBack()
            // The game keeps the scroll up behind the reward screen; 0 x 0 shouldn't reappear there.
            => Assert.False(Show(battleEnded: true, phase: ScorePhase.Ready, scrollVisible: true));

        [Theory]
        [InlineData(ScorePhase.Counting)]
        [InlineData(ScorePhase.Result)]
        public void AfterTheBattle_LeavingTheBattleSceneHides(ScorePhase phase)
            => Assert.False(Show(battleEnded: true, phase: phase, inBattle: false));

        [Theory]
        [InlineData(false, ScorePhase.Ready)]
        [InlineData(false, ScorePhase.Counting)]
        [InlineData(false, ScorePhase.Result)]
        [InlineData(true, ScorePhase.Ready)]
        [InlineData(true, ScorePhase.Counting)]
        [InlineData(true, ScorePhase.Result)]
        public void EndOfRunScreen_AlwaysHides(bool battleEnded, ScorePhase phase)
            => Assert.False(Show(endOfRun: true, battleEnded: battleEnded, phase: phase));

        [Theory]
        [InlineData(ScorePhase.Counting)]
        [InlineData(ScorePhase.Result)]
        public void DuringTheBattle_ShotInPlayOrOnShowIgnoresTheScroll(ScorePhase phase)
            => Assert.True(Show(phase: phase, inBattle: false, scrollVisible: false));

        [Fact]
        public void BetweenShots_NeedsABattle() => Assert.False(Show(inBattle: false));

        [Fact]
        public void BetweenShots_NeedsTheScroll() => Assert.False(Show(scrollVisible: false));

        [Theory]
        [InlineData(ScorePhase.Ready)]
        [InlineData(ScorePhase.Counting)]
        [InlineData(ScorePhase.Result)]
        public void SettingOffOrSuppressed_AlwaysHides(ScorePhase phase)
        {
            Assert.False(Show(showScore: false, phase: phase));
            Assert.False(Show(suppressed: true, phase: phase));
        }

        [Fact]
        public void NextBattle_ShowsAgainOnceTheFlagIsCleared()
        {
            Assert.False(Show(battleEnded: true));
            Assert.True(Show(battleEnded: false));
        }
    }
}
