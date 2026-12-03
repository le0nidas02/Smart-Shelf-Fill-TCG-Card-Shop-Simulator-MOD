using System.Collections.Generic;
using System.Linq;
using SmartShelfFill.Core;
using Xunit;

namespace SmartShelfFill.Tests
{
    /// <summary>Feature 1: fill a sales slot (SPEC S1-S14, test cases T1-T9, safety rule L1).</summary>
    public class SalesSlotFillerTests
    {
        [Fact]
        public void T1_EmptySlot_IsFilledUntilFull_FromOneBox()
        {
            var slot = FakeSlot.Sales(count: 0, capacity: 6);
            var box = FakeBox.Closed(items: 8);

            F6Outcome outcome = Make.Run(slot, box);

            Assert.Equal(6, slot.Count);
            Assert.Equal(2, box.ItemCount);
            Assert.Equal(6, outcome.ItemsMoved);
            Assert.Equal(1, outcome.BoxesUsed);
            Assert.Equal(1, box.OpenCalls);
            Assert.False(outcome.Aborted);
            Assert.Equal(Hint.None, outcome.Hint);
        }

        [Fact]
        public void PartlyFilledSlot_GetsExactlyTheMissingItems()
        {
            var slot = FakeSlot.Sales(count: 4, capacity: 16);
            var first = FakeBox.Closed(items: 8, distance: 1);
            var second = FakeBox.Closed(items: 8, distance: 2);
            var bin = new FakeBin();

            F6Outcome outcome = Make.Run(slot, bin, Make.Settings(), first, second);

            Assert.Equal(16, slot.Count);
            Assert.Equal(12, outcome.ItemsMoved);
            Assert.Equal(0, first.ItemCount);
            Assert.Equal(4, second.ItemCount);
            Assert.Single(bin.Trashed);
            Assert.Same(first, bin.Trashed[0]);
        }

        [Fact]
        public void SeveralBoxes_AreUsed_AndEmptyOnesAreDisposed()
        {
            var slot = FakeSlot.Sales(count: 0, capacity: 16);
            var a = FakeBox.Closed(items: 8, distance: 1);
            var b = FakeBox.Closed(items: 8, distance: 2);
            var c = FakeBox.Closed(items: 8, distance: 3);
            var bin = new FakeBin();

            F6Outcome outcome = Make.Run(slot, bin, Make.Settings(), a, b, c);

            Assert.Equal(16, outcome.ItemsMoved);
            Assert.Equal(2, outcome.BoxesUsed);
            Assert.Equal(2, outcome.BoxesDisposed);
            Assert.Equal(2, bin.Trashed.Count);
            Assert.Equal(0, c.TotalCalls);
        }

        [Fact]
        public void S8_OpenedSmallBoxes_AreUsedFirst()
        {
            var slot = FakeSlot.Sales(count: 0, capacity: 4);
            var bigClosedNear = FakeBox.Closed(items: 8, distance: 1);
            var smallOpenFar = FakeBox.Opened(items: 3, distance: 10);

            Make.Run(slot, bigClosedNear, smallOpenFar);

            Assert.Equal(0, smallOpenFar.ItemCount);
            Assert.Equal(7, bigClosedNear.ItemCount);
        }

        [Fact]
        public void T2_FullSlot_TouchesNothing()
        {
            var slot = FakeSlot.Sales(count: 6, capacity: 6);
            var box = FakeBox.Closed();

            F6Outcome outcome = Make.Run(slot, box);

            Assert.Equal(Hint.SlotFull, outcome.Hint);
            Assert.Equal(PlayerMessages.SlotFull, outcome.PlayerMessage);
            Assert.Equal(0, box.TotalCalls);
        }

        [Fact]
        public void T4_SlotWithoutLabel_IsNeverFilled()
        {
            var slot = FakeSlot.Sales(product: ProductId.None);
            var box = FakeBox.Closed();

            F6Outcome outcome = Make.Run(slot, box);

            Assert.Equal(Hint.NoLabel, outcome.Hint);
            Assert.Equal(PlayerMessages.SalesSlotWithoutProduct, outcome.PlayerMessage);
            Assert.Equal(0, box.TotalCalls);
            Assert.Equal(0, slot.Count);
        }

        [Fact]
        public void T3_NoMatchingBox_GivesHint()
        {
            var slot = FakeSlot.Sales();
            var otherProduct = FakeBox.Closed(product: Make.OtherProduct);

            F6Outcome outcome = Make.Run(slot, otherProduct);

            Assert.Equal(Hint.NoMatchingBox, outcome.Hint);
            Assert.Contains("No free loose box", outcome.Summary);
            Assert.Equal("No box of 100 found.", outcome.PlayerMessage);
            Assert.Equal(0, otherProduct.TotalCalls);
        }

        [Fact]
        public void S14_BoxesOfWorkers_AreNeverTouched_AndMentioned()
        {
            var slot = FakeSlot.Sales();
            var workersBox = FakeBox.Closed();
            workersBox.Availability = BoxAvailability.ClaimedByWorker;

            F6Outcome outcome = Make.Run(slot, workersBox);

            Assert.Equal(0, workersBox.TotalCalls);
            Assert.Contains("used by workers", outcome.Summary);
            Assert.Contains("1 used by a worker", outcome.PlayerMessage);
        }

        [Theory]
        [InlineData(BoxAvailability.InWarehouse)]
        [InlineData(BoxAvailability.Moving)]
        [InlineData(BoxAvailability.Carried)]
        [InlineData(BoxAvailability.Invalid)]
        public void BusyBoxes_AreNeverTouched(BoxAvailability availability)
        {
            var slot = FakeSlot.Sales();
            var busy = FakeBox.Closed();
            busy.Availability = availability;

            Make.Run(slot, busy);

            Assert.Equal(0, busy.TotalCalls);
            Assert.Equal(0, slot.Count);
        }

        [Fact]
        public void LooseBoxesSwitchedOff_DoesNothing()
        {
            var slot = FakeSlot.Sales();
            var box = FakeBox.Closed();

            F6Outcome outcome = Make.Run(slot, new FakeBin(), Make.Settings(useLooseBoxes: false), box);

            Assert.Equal(0, box.TotalCalls);
            Assert.Equal(Hint.NoMatchingBox, outcome.Hint);
            Assert.Equal(PlayerMessages.LooseBoxesTurnedOff, outcome.PlayerMessage);
        }

        [Fact]
        public void L1_GameRejectsItem_StopsImmediately_WithoutRetry()
        {
            var slot = FakeSlot.Sales();
            var stubborn = FakeBox.Closed();
            stubborn.GameRejectsItems = true;
            var fine = FakeBox.Closed(distance: 5);

            F6Outcome outcome = Make.Run(slot, stubborn, fine);

            Assert.True(outcome.Aborted);
            Assert.Contains("did not put the item", outcome.AbortReason);
            Assert.Equal(1, stubborn.PutCalls);
            Assert.Equal(0, fine.TotalCalls);
            Assert.Equal(Hint.None, outcome.Hint);
            Assert.Equal(PlayerMessages.Stopped, outcome.PlayerMessage);
        }

        [Fact]
        public void OnlyJammedBoxes_PlayerIsToldToTryAgain()
        {
            var slot = FakeSlot.Sales(capacity: 5);
            var jammed = FakeBox.Closed();
            jammed.CannotOpen = true;

            F6Outcome outcome = Make.Run(slot, jammed);

            Assert.False(outcome.Aborted);
            Assert.Equal(0, slot.Count);
            Assert.Equal(Hint.NoMatchingBox, outcome.Hint);
            Assert.Contains("right now", outcome.PlayerMessage);
        }

        [Fact]
        public void BoxThatCannotBeOpened_IsSkipped_NextBoxIsUsed()
        {
            var slot = FakeSlot.Sales(capacity: 5);
            var jammed = FakeBox.Closed(distance: 1);
            jammed.CannotOpen = true;
            var fine = FakeBox.Closed(distance: 2);

            F6Outcome outcome = Make.Run(slot, jammed, fine);

            Assert.Equal(0, jammed.PutCalls);
            Assert.Equal(5, slot.Count);
            Assert.False(outcome.Aborted);
        }

        [Fact]
        public void BoxWithoutItemObjects_IsSkipped_InsteadOfCrashingTheGame()
        {
            var slot = FakeSlot.Sales(capacity: 5);
            var broken = FakeBox.Opened(items: 5, distance: 1);
            broken.SpawnedItemObjects = 0; // the game reports items but has no objects
            var fine = FakeBox.Closed(distance: 2);

            Make.Run(slot, broken, fine);

            Assert.Equal(0, broken.PutCalls);
            Assert.Equal(5, slot.Count);
        }

        [Fact]
        public void L1_HardLimit_StopsEvenIfGameNeverReportsFull()
        {
            var slot = FakeSlot.Sales(capacity: 10_000);
            slot.AlwaysReportsFreeSpace = true;
            FakeBox[] boxes = Enumerable.Range(0, 70).Select(i => FakeBox.Closed(items: 8, distance: i)).ToArray();

            F6Outcome outcome = Make.Run(slot, boxes);

            Assert.Equal(SalesSlotFiller.MaxItemsPerPress, outcome.ItemsMoved);
            Assert.True(outcome.Aborted);
            Assert.Contains("limit of", outcome.AbortReason);
        }

        [Fact]
        public void KeepMode_LeavesEmptyBoxesWhereTheyAre()
        {
            var slot = FakeSlot.Sales(capacity: 8);
            var box = FakeBox.Closed(items: 8);
            var bin = new FakeBin();

            F6Outcome outcome = Make.Run(slot, bin, Make.Settings(EmptyBoxMode.Keep), box);

            Assert.Equal(0, box.ItemCount);
            Assert.Equal(0, outcome.BoxesDisposed);
            Assert.Equal(0, bin.StorageRequests + bin.TrashRequests);
        }

        [Fact]
        public void PartlyUsedBox_IsNeverDisposed()
        {
            var slot = FakeSlot.Sales(capacity: 3);
            var box = FakeBox.Closed(items: 8);
            var bin = new FakeBin();

            Make.Run(slot, bin, Make.Settings(), box);

            Assert.Equal(5, box.ItemCount);
            Assert.Empty(bin.Trashed);
            Assert.Empty(bin.Stored);
        }

        [Fact]
        public void Summary_IsReadable()
        {
            var slot = FakeSlot.Sales(count: 2, capacity: 6);

            F6Outcome outcome = Make.Run(slot, FakeBox.Closed(items: 8));

            Assert.Contains("4 item(s) from 1 box(es) put on the shelf", outcome.Summary);
            Assert.Contains("2 -> 6/6", outcome.Summary);
        }
    
        [Fact]
        public void S16_ClosedBoxesInTheOpenCloseQueue_AreReleased_AndUsed()
        {
            // Regression 1.1.0 (in game): with hundreds of boxes in the game's open/close queue, closed boxes stayed
            // locked for minutes and could not be opened. The lock is released with the game's own method.
            var slot = FakeSlot.Sales(capacity: 16);
            var first = FakeBox.Closed(distance: 1);
            var second = FakeBox.Closed(distance: 2);
            first.IsOpenCloseLocked = true;
            second.IsOpenCloseLocked = true;

            F6Outcome outcome = Make.Run(slot, first, second);

            Assert.Equal(16, slot.Count);
            Assert.Equal(1, first.ReleaseCalls);
            Assert.Equal(1, second.ReleaseCalls);
            Assert.Equal(1, first.OpenCalls);
            Assert.False(outcome.Aborted);
        }

        [Fact]
        public void S16_OpenBoxes_AreNeverReleased()
        {
            // An open box can be used as it is; its lock is none of our business.
            var slot = FakeSlot.Sales(capacity: 4);
            var open = FakeBox.Opened(items: 8);
            open.IsOpenCloseLocked = true;

            Make.Run(slot, open);

            Assert.Equal(4, slot.Count);
            Assert.Equal(0, open.ReleaseCalls);
            Assert.Equal(0, open.OpenCalls);
        }
    }
}
