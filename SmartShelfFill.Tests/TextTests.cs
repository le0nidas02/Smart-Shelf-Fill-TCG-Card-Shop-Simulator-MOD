using SmartShelfFill.Core;
using Xunit;

namespace SmartShelfFill.Tests
{
    /// <summary>Identifiers to words (same rule as the ShopOS tablet).</summary>
    public class WordsTests
    {
        [Theory]
        [InlineData("FillKey", "Fill Key")]
        [InlineData("EmptyBoxHandling", "Empty Box Handling")]
        [InlineData("UseLooseBoxes", "Use Loose Boxes")]
        [InlineData("DebugLogging", "Debug Logging")]
        [InlineData("Enabled", "Enabled")]
        [InlineData("StorageThenTrash", "Storage Then Trash")]
        [InlineData("EXTeamMagmavsTeamAquaBoosterBox", "EX Team Magmavs Team Aqua Booster Box")]
        [InlineData("BasicCardPack32", "Basic Card Pack 32")]
        [InlineData("snake_case-name", "Snake case name")]
        [InlineData("already spaced  out", "Already spaced out")]
        public void SplitsIdentifiersIntoWords(string identifier, string expected)
        {
            Assert.Equal(expected, Words.FromIdentifier(identifier));
        }

        [Fact]
        public void EmptyOrNull_StaysEmpty()
        {
            Assert.Equal("", Words.FromIdentifier(""));
            Assert.Equal("", Words.FromIdentifier(null));
            Assert.Equal("___", Words.FromIdentifier("___"));
        }
    }

    /// <summary>Messages for the player (S11).</summary>
    public class PlayerMessagesTests
    {
        [Fact]
        public void SalesSlot_NoBox_MentionsWorkers()
        {
            var search = new BoxSearch { ReservedByWorkers = 2 };
            Assert.Equal("No box of Tetramon Pack found (2 used by workers).",
                PlayerMessages.NoBoxForSalesSlot("Tetramon Pack", search));
        }

        [Fact]
        public void SalesSlot_IgnoresStorageOnlyReasons()
        {
            var search = new BoxSearch { PartlyUsed = 3, OtherSize = 1 };
            Assert.Equal("No box of Tetramon Pack found.", PlayerMessages.NoBoxForSalesSlot("Tetramon Pack", search));
        }

        [Fact]
        public void StorageSlot_ListsAllReasons()
        {
            var search = new BoxSearch { PartlyUsed = 2, OtherSize = 1, ReservedByWorkers = 1 };
            Assert.Equal("No full box of Tetramon Pack found (2 not full, 1 wrong size, 1 used by a worker).",
                PlayerMessages.NoBoxForStorageSlot("Tetramon Pack", search));
        }

        [Fact]
        public void LongProductNames_AreShortened()
        {
            string longName = new string('x', 100);
            string shortened = PlayerMessages.Shorten(longName);

            Assert.True(shortened.Length <= PlayerMessages.MaxProductNameLength);
            Assert.EndsWith("...", shortened);
        }

        [Fact]
        public void MissingProductName_IsReplaced()
        {
            Assert.Equal("this product", PlayerMessages.Shorten(null));
            Assert.Equal("this product", PlayerMessages.Shorten("   "));
            Assert.Equal("No box of this product found.", PlayerMessages.NoBoxForSalesSlot(null, null));
        }

        [Fact]
        public void AllMessages_FitIntoOneLine()
        {
            // Extreme case: long product name and all three reasons with large numbers. May take at most two lines;
            // normal messages (see below) fit into one line.
            var search = new BoxSearch { PartlyUsed = 99, OtherSize = 99, ReservedByWorkers = 99 };
            string longest = PlayerMessages.NoBoxForStorageSlot(new string('x', 100), search);
            Assert.True(longest.Length <= 2 * PlayerMessages.LineLength, $"too long ({longest.Length}): {longest}");

            foreach (string message in new[]
            {
                PlayerMessages.SlotFull, PlayerMessages.SalesSlotWithoutProduct, PlayerMessages.StorageSlotWithoutProduct,
                PlayerMessages.NotAShelf, PlayerMessages.LooseBoxesTurnedOff, PlayerMessages.Stopped,
                PlayerMessages.RestockAllNothingToDo, PlayerMessages.RestockAllStoppedForSafety, PlayerMessages.RestockAllUnavailable,
                PlayerMessages.RestockAllStarting(999),
                PlayerMessages.RestockAtDayEndStarting(999),
                PlayerMessages.NoBoxForSalesSlot("Tetramon Pack", new BoxSearch { ReservedByWorkers = 2 }),
            })
            {
                Assert.True(message.Length <= PlayerMessages.LineLength, $"too long ({message.Length}): {message}");
            }
        }
    }
}
