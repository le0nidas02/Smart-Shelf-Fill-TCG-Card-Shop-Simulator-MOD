using System.Linq;
using SmartShelfFill.Core;
using Xunit;

namespace SmartShelfFill.Tests
{
    /// <summary>Feature 2: fill a storage slot (SPEC W1-W9, test cases WT1-WT7, safety rule L1).</summary>
    public class WarehouseSlotFillerTests
    {
        [Fact]
        public void WT1_FullBoxes_AreStoredUntilSlotIsFull()
        {
            var slot = FakeSlot.Warehouse(count: 0, capacity: 2, big: true);
            var a = FakeBox.Closed(big: true, distance: 1);
            var b = FakeBox.Closed(big: true, distance: 2);
            var c = FakeBox.Closed(big: true, distance: 3);

            F6Outcome outcome = Make.Run(slot, a, b, c);

            Assert.Equal(2, outcome.BoxesStored);
            Assert.Equal(2, slot.Reserved);
            Assert.Equal(1, a.StoreCalls);
            Assert.Equal(1, b.StoreCalls);
            Assert.Equal(0, c.StoreCalls);
            Assert.False(outcome.Aborted);
        }

        [Fact]
        public void WT2_FullSlot_MakesNoAttemptAtAll()
        {
            var slot = FakeSlot.Warehouse(count: 2, capacity: 2);
            var box = FakeBox.Closed(big: true);

            F6Outcome outcome = Make.Run(slot, box);

            Assert.Equal(Hint.SlotFull, outcome.Hint);
            Assert.Equal(0, box.TotalCalls);
        }

        [Fact]
        public void WT7_SlotBecomesFull_NoFurtherAttempts()
        {
            // The Auto Store Boxes bug: keep trying to push boxes into a full slot.
            var slot = FakeSlot.Warehouse(count: 1, capacity: 2, big: true);
            FakeBox[] boxes = Enumerable.Range(0, 10).Select(i => FakeBox.Closed(big: true, distance: i)).ToArray();

            F6Outcome outcome = Make.Run(slot, boxes);

            Assert.Equal(1, outcome.BoxesStored);
            Assert.Equal(1, boxes.Sum(b => b.StoreCalls));
            Assert.False(slot.HasFreeSpace);
        }

        [Fact]
        public void WT3_SlotWithoutProduct_IsSkipped()
        {
            var slot = FakeSlot.Warehouse(product: ProductId.None);
            var box = FakeBox.Closed(big: true);

            F6Outcome outcome = Make.Run(slot, box);

            Assert.Equal(Hint.NoLabel, outcome.Hint);
            Assert.Equal(0, box.TotalCalls);
        }

        [Fact]
        public void WT4_PartlyUsedBoxes_AreNotStored_AndTheMessageSaysWhy()
        {
            var slot = FakeSlot.Warehouse(capacity: 4, big: true);
            var partial = FakeBox.Closed(items: 5, big: true);
            var partialOpen = FakeBox.Opened(items: 3, big: true);

            F6Outcome outcome = Make.Run(slot, partial, partialOpen);

            Assert.Equal(Hint.NoMatchingBox, outcome.Hint);
            Assert.Equal(0, partial.TotalCalls + partialOpen.TotalCalls);
            Assert.Contains("2 not full", outcome.PlayerMessage);
            Assert.Contains("2 not full", outcome.Summary);
        }

        [Fact]
        public void WT8_OpenButFullBox_IsStored_TheGameClosesIt()
        {
            // Regression v0.4.1 (user report, 2026-12-01): an open full box outside gave "Box has no item in it"; it only worked
            // after closing it by hand. The game closes open boxes itself when storing them (DispenseItem).
            var slot = FakeSlot.Warehouse(capacity: 2, big: true);
            var openFull = FakeBox.Opened(items: 8, big: true);

            F6Outcome outcome = Make.Run(slot, openFull);

            Assert.Equal(1, outcome.BoxesStored);
            Assert.Equal(1, openFull.StoreCalls);
            Assert.Equal(0, openFull.OpenCalls);
            Assert.False(openFull.IsOpen);
            Assert.Equal(Hint.None, outcome.Hint);
            Assert.Null(outcome.PlayerMessage);
        }

        [Fact]
        public void WT5_BoxesOfWrongSize_AreIgnored()
        {
            var slot = FakeSlot.Warehouse(count: 1, capacity: 4, big: false);
            var big = FakeBox.Closed(big: true);

            F6Outcome outcome = Make.Run(slot, big);

            Assert.Equal(0, big.TotalCalls);
            Assert.Equal(Hint.NoMatchingBox, outcome.Hint);
            Assert.Contains("1 wrong size", outcome.PlayerMessage);
        }

        [Fact]
        public void WT9_NoBox_MessageNamesTheProduct()
        {
            var slot = FakeSlot.Warehouse(capacity: 2, big: true);
            var action = new ShelfAction(new FakeBin(), new RunJournal(), id => "EXTeamMagmavsTeamAquaBoosterBox",
                id => "EX Team Magma vs Team Aqua Booster Box");

            F6Outcome outcome = action.Run(slot, new IDeliveryBox[0], Make.Origin, Make.Settings());

            Assert.Equal("No full box of EX Team Magma vs Team Aqua... found.", outcome.PlayerMessage);
        }

        [Fact]
        public void W5_EmptySlot_NearestBoxDecidesTheSize()
        {
            var slot = FakeSlot.Warehouse(count: 0, capacity: 4, big: false);
            var nearBig = FakeBox.Closed(big: true, distance: 1);
            var small = FakeBox.Closed(big: false, distance: 2);
            var farBig = FakeBox.Closed(big: true, distance: 3);

            F6Outcome outcome = Make.Run(slot, nearBig, small, farBig);

            Assert.Equal(2, outcome.BoxesStored);
            Assert.Equal(1, nearBig.StoreCalls);
            Assert.Equal(1, farBig.StoreCalls);
            Assert.Equal(0, small.TotalCalls);
        }

        [Fact]
        public void L1_GameRejectsBox_StopsWithoutRetry()
        {
            var slot = FakeSlot.Warehouse(capacity: 4, big: true);
            var rejected = FakeBox.Closed(big: true, distance: 1);
            rejected.GameRejectsStoring = true;
            var other = FakeBox.Closed(big: true, distance: 2);

            F6Outcome outcome = Make.Run(slot, rejected, other);

            Assert.True(outcome.Aborted);
            Assert.Contains("did not accept", outcome.AbortReason);
            Assert.Equal(1, rejected.StoreCalls);
            Assert.Equal(0, other.TotalCalls);
        }

        [Fact]
        public void L1_LyingSlot_StopsAtCapacityPlusOneAttempts()
        {
            var slot = FakeSlot.Warehouse(capacity: 2, big: true);
            slot.AlwaysReportsFreeSpace = true;
            FakeBox[] boxes = Enumerable.Range(0, 10).Select(i => FakeBox.Closed(big: true, distance: i)).ToArray();

            F6Outcome outcome = Make.Run(slot, boxes);

            Assert.True(outcome.Aborted);
            Assert.Contains("limit of", outcome.AbortReason);
            Assert.Equal(3, boxes.Sum(b => b.StoreCalls));
        }

        [Fact]
        public void W8_BoxesOfWorkers_AreNeverStored()
        {
            var slot = FakeSlot.Warehouse(capacity: 2, big: true);
            var workersBox = FakeBox.Closed(big: true);
            workersBox.Availability = BoxAvailability.ClaimedByWorker;

            F6Outcome outcome = Make.Run(slot, workersBox);

            Assert.Equal(0, workersBox.TotalCalls);
            Assert.Contains("used by workers", outcome.Summary);
        }

        [Fact]
        public void BoxesAreNeverOpened_WhenStoring()
        {
            var slot = FakeSlot.Warehouse(capacity: 2, big: true);
            var box = FakeBox.Closed(big: true);

            Make.Run(slot, box);

            Assert.Equal(0, box.OpenCalls);
            Assert.Equal(0, box.PutCalls);
        }
    }
}
