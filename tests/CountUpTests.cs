using PeglinBalatroScore.Core;
using Xunit;

namespace PeglinBalatroScore.Tests
{
    public class CountUpTests
    {
        [Fact]
        public void StartsAtZero() => Assert.Equal(0, CountUp.Value(1000, 0f));

        [Fact]
        public void EndsExactlyOnTheTotal()
        {
            Assert.Equal(1000, CountUp.Value(1000, CountUp.Seconds));
            Assert.Equal(1000, CountUp.Value(1000, 5f));
            Assert.True(CountUp.Done(1000, CountUp.Seconds));
        }

        [Fact]
        public void NeverReachesTheTotalEarly()
        {
            for (float t = 0f; t < CountUp.Seconds; t += 0.01f)
            {
                Assert.True(CountUp.Value(1000, t) < 1000, $"at {t}s");
                Assert.False(CountUp.Done(1000, t));
            }
        }

        [Fact]
        public void RisesSteadily_AndFastAtFirst()
        {
            long previous = -1;
            for (float t = 0f; t <= CountUp.Seconds + 0.01f; t += 0.02f)
            {
                long value = CountUp.Value(1000, t);
                Assert.True(value >= previous, $"went down at {t}s");
                previous = value;
            }
            // Eased out: more than half way by a third of the time.
            Assert.True(CountUp.Value(1000, CountUp.Seconds / 3f) > 500);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        public void NothingToCount_ShowsTheTotalAtOnce(long total)
        {
            Assert.Equal(total, CountUp.Value(total, 0.1f));
            Assert.True(CountUp.Done(total, 0f));
        }

        [Fact]
        public void TotalOfOne_WaitsForTheEnd()
        {
            Assert.Equal(0, CountUp.Value(1, 0.39f));
            Assert.Equal(1, CountUp.Value(1, 0.4f));
        }

        [Fact]
        public void NoDuration_ShowsTheTotalAtOnce() => Assert.Equal(1000, CountUp.Value(1000, 0f, 0f));

        [Fact]
        public void HugeTotals_StayInRange()
        {
            long huge = long.MaxValue / 2;
            long value = CountUp.Value(huge, 0.2f);
            Assert.InRange(value, 1, huge - 1);
            Assert.Equal(huge, CountUp.Value(huge, 1f));
        }

        [Fact]
        public void NegativeElapsed_ShowsZero() => Assert.Equal(0, CountUp.Value(1000, -1f));
    }
}
