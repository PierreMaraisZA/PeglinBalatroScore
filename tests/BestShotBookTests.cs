using System.Linq;
using PeglinBalatroScore.Core;
using Xunit;

namespace PeglinBalatroScore.Tests
{
    public class BestShotBookTests
    {
        private static void Offer(BestShot best, string seed, int shot, long total) => best.Offer(seed, shot, total, out _);

        [Fact]
        public void Slots_KeepTheirOwnBest()
        {
            BestShotBook book = new BestShotBook();
            Offer(book.For(null), "vanilla", 1, 500);
            Offer(book.For("bossrush"), "boss", 1, 90);

            Assert.Equal(500, book.For("").BestFor("vanilla"));
            Assert.Equal(90, book.For("bossrush").BestFor("boss"));
        }

        [Fact]
        public void NewRunInOneSlot_LeavesTheOtherAlone()
        {
            BestShotBook book = new BestShotBook();
            Offer(book.For(""), "vanilla", 1, 500);
            book.For("bossrush").NewRun("boss");

            Assert.Equal(500, book.For("").BestFor("vanilla"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void BlankSlot_IsTheNormalGame(string slot)
        {
            BestShotBook book = new BestShotBook();
            Assert.Same(book.For(""), book.For(slot));
        }

        [Fact]
        public void SlotNames_AreTrimmedAndKeptOnOneLine()
        {
            Assert.Equal("boss rush", BestShotBook.Clean("  boss\nrush \r"));
            BestShotBook book = new BestShotBook();
            Assert.Same(book.For("bossrush"), book.For(" bossrush "));
        }

        [Theory]
        [InlineData("Slot=x")]
        [InlineData("Seed=1")]
        [InlineData("a=b")]
        [InlineData("  padded\t")]
        public void OddSlotNames_RoundTrip(string slot)
        {
            BestShotBook book = new BestShotBook();
            Offer(book.For(""), "vanilla", 1, 500);
            Offer(book.For(slot), "mode", 1, 42);

            BestShotBook loaded = BestShotBook.Parse(book.Serialize());

            Assert.Equal(500, loaded.For("").BestFor("vanilla"));
            Assert.Equal(42, loaded.For(slot).BestFor("mode"));
        }

        [Fact]
        public void UnusedSlot_IsDroppedOnLoad()
        {
            BestShotBook book = new BestShotBook();
            Offer(book.For(""), "vanilla", 1, 500);
            book.For("never played");

            BestShotBook loaded = BestShotBook.Parse(book.Serialize());

            Assert.Equal(500, loaded.For("").BestFor("vanilla"));
            Assert.DoesNotContain("never played", loaded.Serialize());
        }

        [Fact]
        public void RoundTrip_KeepsEverySlot()
        {
            BestShotBook book = new BestShotBook();
            Offer(book.For(""), "123", 1, 500);
            Offer(book.For("bossrush"), "456", 1, 77);
            Offer(book.For("other mode"), "789", 1, 3);

            BestShotBook loaded = BestShotBook.Parse(book.Serialize());

            Assert.Equal(500, loaded.For("").BestFor("123"));
            Assert.Equal(77, loaded.For("bossrush").BestFor("456"));
            Assert.Equal(3, loaded.For("other mode").BestFor("789"));
        }

        [Fact]
        public void FileWithoutSlots_IsTheNormalGamesBest()
        {
            BestShotBook loaded = BestShotBook.Parse("Seed=123\nBest=42\n");
            Assert.Equal(42, loaded.For("").BestFor("123"));
            Assert.Equal(new[] { "" }, loaded.Slots.ToArray());
        }

        [Fact]
        public void NormalGameRecord_IsWrittenWithoutASlotLine()
        {
            BestShotBook book = new BestShotBook();
            Offer(book.For(""), "123", 1, 42);
            Assert.Equal("Seed=123\nBest=42\n", book.Serialize());
        }

        [Fact]
        public void OnlyAnotherSlot_LeavesTheNormalGameEmpty()
        {
            BestShotBook book = new BestShotBook();
            Offer(book.For("bossrush"), "456", 1, 77);

            BestShotBook loaded = BestShotBook.Parse(book.Serialize());

            Assert.Null(loaded.For("").BestFor("456"));
            Assert.Equal(77, loaded.For("bossrush").BestFor("456"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("garbage\nmore garbage")]
        [InlineData("Slot=bossrush\nSeed=1\nBest=not a number\n")]
        public void DamagedOrEmptyFile_GivesNoRecords(string text)
        {
            BestShotBook loaded = BestShotBook.Parse(text);
            Assert.Empty(loaded.Slots);
            Assert.Null(loaded.For("bossrush").BestFor("1"));
        }

        [Fact]
        public void DamagedSlot_DoesNotLoseTheOthers()
        {
            BestShotBook loaded = BestShotBook.Parse("Seed=1\nBest=10\nSlot=broken\nBest=x\nSlot=bossrush\nSeed=2\nBest=20\n");
            Assert.Equal(10, loaded.For("").BestFor("1"));
            Assert.Equal(20, loaded.For("bossrush").BestFor("2"));
            Assert.Null(loaded.For("broken").BestFor("1"));
        }

        [Fact]
        public void RepeatedSlot_KeepsItsFirstRecord()
        {
            BestShotBook loaded = BestShotBook.Parse("Slot=a\nSeed=1\nBest=10\nSlot=a\nSeed=2\nBest=20\n");
            Assert.Equal(10, loaded.For("a").BestFor("1"));
            Assert.Null(loaded.For("a").BestFor("2"));
        }

        [Fact]
        public void WindowsLineEndings_AreRead()
        {
            BestShotBook loaded = BestShotBook.Parse("Seed=1\r\nBest=10\r\nSlot=bossrush\r\nSeed=2\r\nBest=20\r\n");
            Assert.Equal(10, loaded.For("").BestFor("1"));
            Assert.Equal(20, loaded.For("bossrush").BestFor("2"));
        }
    }
}
