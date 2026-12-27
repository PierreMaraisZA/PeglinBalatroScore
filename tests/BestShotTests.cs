using PeglinBalatroScore.Core;
using Xunit;

namespace PeglinBalatroScore.Tests
{
    public class BestShotTests
    {
        private static bool Offer(BestShot best, int shot, long total, string seed = "123")
        {
            best.Offer(seed, shot, total, out bool isNewBest);
            return isNewBest;
        }

        [Fact]
        public void FirstShotOfTheRun_IsNotANewBest()
        {
            BestShot best = new BestShot();
            Assert.False(Offer(best, 1, 50));
            Assert.Equal(50, best.Best);
        }

        [Fact]
        public void BiggerShot_IsANewBest()
        {
            BestShot best = new BestShot();
            Offer(best, 1, 50);
            Assert.True(Offer(best, 2, 51));
            Assert.Equal(51, best.Best);
        }

        [Fact]
        public void EqualOrSmallerShot_IsNotANewBest()
        {
            BestShot best = new BestShot();
            Offer(best, 1, 50);
            Assert.False(Offer(best, 2, 50));
            Assert.False(Offer(best, 3, 10));
            Assert.Equal(50, best.Best);
        }

        [Fact]
        public void ZeroDamageShot_ChangesNothing()
        {
            BestShot best = new BestShot();
            best.Offer("123", 1, 50, out _);
            Assert.False(best.Offer("123", 2, 0, out bool isNewBest));
            Assert.False(isNewBest);
            Assert.Equal(50, best.Best);
            best.NewRun("123");
            best.Offer("123", 3, 0, out _);
            Assert.Null(best.BestFor("123"));
            // The next real shot is still the run's first.
            Assert.False(Offer(best, 4, 40));
        }

        [Fact]
        public void CorrectedTotal_IsMeasuredAgainstTheBestFromBeforeTheShot()
        {
            BestShot best = new BestShot();
            // The run's first shot, corrected upwards as the attack goes out: still not a new best.
            Offer(best, 1, 50);
            Assert.False(Offer(best, 1, 60));
            Assert.Equal(60, best.Best);

            // A later shot beats it, then is corrected: still a new best, and the best follows the correction.
            Assert.True(Offer(best, 2, 70));
            Assert.True(Offer(best, 2, 80));
            Assert.Equal(80, best.Best);

            // Corrected down below the old best: no longer a new best, and the best goes back to the one from before.
            Assert.False(Offer(best, 2, 55));
            Assert.Equal(60, best.Best);
        }

        [Fact]
        public void CorrectedDownwards_TheBestFollowsTheRealTotal()
        {
            BestShot best = new BestShot();
            Offer(best, 1, 50);
            Assert.True(Offer(best, 2, 90));
            Assert.True(Offer(best, 2, 70));
            Assert.Equal(70, best.Best);
        }

        [Fact]
        public void NegativeTotal_ChangesNothing()
        {
            BestShot best = new BestShot();
            Offer(best, 1, 50);
            Assert.False(Offer(best, 2, -5));
            Assert.Equal(50, best.Best);
        }

        [Fact]
        public void NullSeed_IsTheSameRunAsEmpty()
        {
            BestShot best = new BestShot();
            Offer(best, 1, 50, seed: null);
            Assert.Equal(50, best.BestFor(""));
            Assert.True(Offer(best, 2, 60, seed: ""));
        }

        [Fact]
        public void FreshRun_WithNoShotYet_SurvivesSaveAndLoad()
        {
            BestShot best = new BestShot();
            best.NewRun("abc");
            BestShot loaded = BestShot.Parse(best.Serialize());
            Assert.Equal("abc", loaded.Seed);
            Assert.Equal(0, loaded.Best);
            // So the first shot after continuing is not mistaken for another run's.
            Assert.False(Offer(loaded, 1, 40, seed: "abc"));
            Assert.Equal(40, loaded.Best);
        }

        [Fact]
        public void AnotherSeed_StartsAFreshBest()
        {
            BestShot best = new BestShot();
            Offer(best, 1, 500, "111");
            Assert.False(Offer(best, 2, 10, "222"));
            Assert.Equal(10, best.Best);
            Assert.Equal("222", best.Seed);
            Assert.Null(best.BestFor("111"));
        }

        [Fact]
        public void NewRun_OnTheSameSeed_ForgetsTheBest()
        {
            BestShot best = new BestShot();
            Offer(best, 1, 500);
            Assert.True(best.NewRun("123"));
            Assert.Null(best.BestFor("123"));
            Assert.False(Offer(best, 2, 20));
        }

        [Fact]
        public void NewRun_WithNothingToForget_ReportsNoChange()
        {
            BestShot best = new BestShot();
            best.NewRun("123");
            Assert.False(best.NewRun("123"));
        }

        [Fact]
        public void BestFor_NullSeed_IsTreatedAsEmpty()
        {
            BestShot best = new BestShot();
            best.Offer(null, 1, 30, out _);
            Assert.Equal(30, best.BestFor(null));
            Assert.Equal(30, best.BestFor(string.Empty));
        }

        [Fact]
        public void SaveAndLoad_RoundTrips()
        {
            BestShot best = new BestShot();
            Offer(best, 1, 123456789012, "9876543210");
            BestShot loaded = BestShot.Parse(best.Serialize());
            Assert.Equal("9876543210", loaded.Seed);
            Assert.Equal(123456789012, loaded.Best);
        }

        [Fact]
        public void Loaded_ContinuedRun_KeepsItsBest()
        {
            BestShot before = new BestShot();
            Offer(before, 1, 200);
            BestShot loaded = BestShot.Parse(before.Serialize());
            Assert.False(Offer(loaded, 1, 150));
            Assert.True(Offer(loaded, 2, 201));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("garbage")]
        [InlineData("Seed=123\n")]
        [InlineData("Best=50\n")]
        [InlineData("Seed=123\nBest=lots\n")]
        [InlineData("Seed=123\nBest=-5\n")]
        [InlineData("Seed=123\nBest=99999999999999999999999\n")]
        public void DamagedFile_GivesAnEmptyRecord(string text)
        {
            BestShot loaded = BestShot.Parse(text);
            Assert.Equal(string.Empty, loaded.Seed);
            Assert.Equal(0, loaded.Best);
        }

        [Fact]
        public void WindowsLineEndingsAndUnknownKeys_StillLoad()
        {
            BestShot loaded = BestShot.Parse("Version=2\r\nSeed=123\r\nBest=77\r\n");
            Assert.Equal("123", loaded.Seed);
            Assert.Equal(77, loaded.Best);
        }
    }
}
