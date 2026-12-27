using PeglinBalatroScore.Core;
using Xunit;

namespace PeglinBalatroScore.Tests
{
    public class ShotLabelsTests
    {
        [Theory]
        [InlineData(false, 0, false, "")]
        [InlineData(false, 1, false, "")]
        [InlineData(true, 1, false, "CRIT")]
        [InlineData(false, 2, false, "MULTIBALL")]
        [InlineData(false, 1, true, "HEAL")]
        [InlineData(true, 3, false, "CRIT + MULTIBALL")]
        [InlineData(true, 1, true, "CRIT + HEAL")]
        [InlineData(false, 2, true, "MULTIBALL + HEAL")]
        [InlineData(true, 2, true, "CRIT + MULTIBALL + HEAL")]
        [InlineData(false, -1, false, "")]
        public void Build_NamesWhatApplies_InAFixedOrder(bool crit, int balls, bool heal, string expected)
        {
            Assert.Equal(expected, ShotLabels.Build(crit, balls, heal));
        }
    }
}
