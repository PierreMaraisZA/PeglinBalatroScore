using PeglinBalatroScore.Core;
using Xunit;

namespace PeglinBalatroScore.Tests
{
    public class GameVersionRangeTests
    {
        [Theory]
        [InlineData("2.0.12")]
        [InlineData("2.0.13")]
        [InlineData("2.0.16")]
        [InlineData("2.0.20")]
        [InlineData(" 2.0.20 ")]
        public void VersionsFromOldestToNewest_AreInRange(string version)
        {
            Assert.True(GameVersionRange.Contains(version, "2.0.12", "2.0.20"));
        }

        [Theory]
        [InlineData("2.0.11")]
        [InlineData("2.0.21")]
        [InlineData("2.1.0")]
        [InlineData("1.9.99")]
        public void VersionsOutsideTheRange_AreNot(string version)
        {
            Assert.False(GameVersionRange.Contains(version, "2.0.12", "2.0.20"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("dev")]
        [InlineData("2.0.20b")]
        public void UnreadableVersions_AreNotInRange(string version)
        {
            Assert.False(GameVersionRange.Contains(version, "2.0.12", "2.0.20"));
        }

        [Fact]
        public void NumbersCompareAsNumbers_NotText()
        {
            // As text "2.0.9" sorts after "2.0.12"; as a version it comes before.
            Assert.False(GameVersionRange.Contains("2.0.9", "2.0.12", "2.0.20"));
        }
    }
}
