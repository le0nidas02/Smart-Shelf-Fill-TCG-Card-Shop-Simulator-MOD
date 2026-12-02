using System.Collections.Generic;
using System.Linq;
using SmartShelfFill.Core;
using Xunit;

namespace SmartShelfFill.Tests
{
    /// <summary>Box selection (S7, S8, S14, W3, W5, W8).</summary>
    public class BoxSelectionTests
    {
        [Fact]
        public void Sales_OnlyFreeNonEmptyBoxesOfTheSameProduct()
        {
            var free = FakeBox.Closed();
            var other = FakeBox.Closed(product: Make.OtherProduct);
            var empty = FakeBox.Opened(items: 0);
            var claimed = FakeBox.Closed();
            claimed.Availability = BoxAvailability.ClaimedByWorker;
            var stored = FakeBox.Closed();
            stored.Availability = BoxAvailability.InWarehouse;

            BoxSearch search = BoxSelection.ForSalesSlot(
                new IDeliveryBox[] { free, other, empty, claimed, stored }, Make.Product, Make.Origin);

            Assert.Single(search.Usable);
            Assert.Same(free, search.Usable[0]);
            Assert.Equal(1, search.ReservedByWorkers);
        }

        [Fact]
        public void Sales_FewestItemsFirst_ThenNearest()
        {
            var eightNear = FakeBox.Closed(items: 8, distance: 0.5f);
            var eightFar = FakeBox.Closed(items: 8, distance: 1f);
            var threeFar = FakeBox.Opened(items: 3, distance: 5f);
            var threeNear = FakeBox.Opened(items: 3, distance: 2f);

            BoxSearch search = BoxSelection.ForSalesSlot(
                new IDeliveryBox[] { eightFar, threeFar, eightNear, threeNear }, Make.Product, Make.Origin);

            Assert.Equal(new IDeliveryBox[] { threeNear, threeFar, eightNear, eightFar }, search.Usable);
        }

        [Fact]
        public void Sales_NoLabel_OrNoBoxes_GiveEmptyList()
        {
            Assert.Empty(BoxSelection.ForSalesSlot(new IDeliveryBox[] { FakeBox.Closed() }, ProductId.None, Make.Origin).Usable);
            Assert.Empty(BoxSelection.ForSalesSlot(null, Make.Product, Make.Origin).Usable);
            Assert.Empty(BoxSelection.ForSalesSlot(new IDeliveryBox[] { null }, Make.Product, Make.Origin).Usable);
        }

        [Fact]
        public void EmptyBoxesOfWorkers_AreNotCountedAsReserved()
        {
            var emptyWorkersBox = FakeBox.Opened(items: 0);
            emptyWorkersBox.Availability = BoxAvailability.ClaimedByWorker;

            BoxSearch search = BoxSelection.ForSalesSlot(new IDeliveryBox[] { emptyWorkersBox }, Make.Product, Make.Origin);

            Assert.Equal(0, search.ReservedByWorkers);
        }

        [Fact]
        public void Warehouse_FullBoxes_OpenOrClosed_PartlyUsedOnesNot()
        {
            // Regression v0.4.1: open but full boxes were not stored ("Box has no item in it").
            // The game closes an open box itself when storing it (DispenseItem).
            var slot = FakeSlot.Warehouse(capacity: 4, big: false);
            var fullClosed = FakeBox.Closed(items: 8, full: 8, distance: 1);
            var fullOpen = FakeBox.Opened(items: 8, full: 8, distance: 2);
            var partlyUsed = FakeBox.Closed(items: 7, full: 8, distance: 3);

            BoxSearch search = BoxSelection.ForWarehouseSlot(new IDeliveryBox[] { fullOpen, partlyUsed, fullClosed }, slot);

            Assert.Equal(new IDeliveryBox[] { fullClosed, fullOpen }, search.Usable);
            Assert.Equal(1, search.PartlyUsed);
            Assert.Equal(0, search.OtherSize);
        }

        [Fact]
        public void Warehouse_SlotWithBoxes_KeepsItsSize_AndCountsTheOthers()
        {
            var slot = FakeSlot.Warehouse(count: 1, capacity: 4, big: true);
            var small = FakeBox.Closed(big: false, distance: 1);
            var big = FakeBox.Closed(big: true, distance: 5);

            BoxSearch search = BoxSelection.ForWarehouseSlot(new IDeliveryBox[] { small, big }, slot);

            Assert.Equal(new IDeliveryBox[] { big }, search.Usable);
            Assert.Equal(1, search.OtherSize);
        }

        [Fact]
        public void Warehouse_FlyingBoxesAlreadyFixTheSize()
        {
            var slot = FakeSlot.Warehouse(count: 0, capacity: 4, big: false);
            slot.Reserved = 1; // a small box is flying into the slot
            var nearBig = FakeBox.Closed(big: true, distance: 1);
            var small = FakeBox.Closed(big: false, distance: 2);

            BoxSearch search = BoxSelection.ForWarehouseSlot(new IDeliveryBox[] { nearBig, small }, slot);

            Assert.Equal(new IDeliveryBox[] { small }, search.Usable);
        }

        [Fact]
        public void Warehouse_NearestToTheSlotFirst()
        {
            var slot = FakeSlot.Warehouse(capacity: 4, big: true);
            slot.Position = new Position3(10, 0, 0);
            var far = FakeBox.Closed(big: true, distance: 0);
            var near = FakeBox.Closed(big: true, distance: 9);

            BoxSearch search = BoxSelection.ForWarehouseSlot(new IDeliveryBox[] { far, near }, slot);

            Assert.Equal(new IDeliveryBox[] { near, far }, search.Usable);
        }

        [Fact]
        public void Warehouse_CountsWhyNothingFits()
        {
            var slot = FakeSlot.Warehouse(count: 1, capacity: 4, big: true);
            var partly = FakeBox.Opened(items: 3, big: true);
            var small = FakeBox.Closed(big: false);
            var workers = FakeBox.Closed(big: true);
            workers.Availability = BoxAvailability.ClaimedByWorker;

            BoxSearch search = BoxSelection.ForWarehouseSlot(new IDeliveryBox[] { partly, small, workers }, slot);

            Assert.Empty(search.Usable);
            Assert.Equal(1, search.PartlyUsed);
            Assert.Equal(1, search.OtherSize);
            Assert.Equal(1, search.ReservedByWorkers);
        }

        [Fact]
        public void Warehouse_NoSlot_DoesNotCrash()
        {
            Assert.Empty(BoxSelection.ForWarehouseSlot(new IDeliveryBox[] { FakeBox.Closed() }, null).Usable);
        }
    }

    /// <summary>When may the mod act? (S12)</summary>
    public class PlayerGuardTests
    {
        public static IEnumerable<object[]> AllBusyModes => PlayerGuard.BusyModeFields.Select(name => new object[] { name });

        [Fact]
        public void NoPlayer_NothingHappens()
        {
            Assert.False(PlayerGuard.CanAct(false, _ => false, out string reason));
            Assert.Contains("player", reason);
        }

        [Fact]
        public void NormalWalking_IsAllowed()
        {
            Assert.True(PlayerGuard.CanAct(true, _ => false, out string reason));
            Assert.Null(reason);
        }

        [Theory]
        [MemberData(nameof(AllBusyModes))]
        public void EveryBusyMode_BlocksF6(string busyField)
        {
            Assert.False(PlayerGuard.CanAct(true, mode => mode == busyField, out string reason));
            Assert.Contains(PlayerGuard.ReadableName(busyField), reason);
        }

        [Fact]
        public void SettingsMenuOpen_BlocksF6()
        {
            // The key may be being rebound in the F1 menu: that must not start a run.
            Assert.False(PlayerGuard.CanAct(true, true, _ => false, out string reason));
            Assert.Contains("F1", reason);
            Assert.True(PlayerGuard.CanAct(true, false, _ => false, out _));
        }

        [Fact]
        public void Regression_AltTab_GuardUsesGameModes_NotTheMouseCursor()
        {
            // v0.3.0: after Alt-Tab the cursor was visible, so the fill key did nothing.
            // Since v0.3.1 there is no cursor parameter; only the game's mode flags count.
            Assert.Contains("m_IsInUIMode", PlayerGuard.BusyModeFields);
            Assert.Contains("m_IsPhoneScreenMode", PlayerGuard.BusyModeFields);
            Assert.True(PlayerGuard.CanAct(true, _ => false, out _));
        }

        [Fact]
        public void ReadableName_RemovesFieldPrefix()
        {
            Assert.Equal("HoldBoxMode", PlayerGuard.ReadableName("m_IsHoldBoxMode"));
            Assert.Equal("Other", PlayerGuard.ReadableName("Other"));
            Assert.Null(PlayerGuard.ReadableName(null));
        }
    }

    /// <summary>Disposing of empty boxes (S10).</summary>
    public class EmptyBoxDisposalTests
    {
        [Fact]
        public void NonEmptyBox_IsNeverDisposed()
        {
            var bin = new FakeBin();
            Assert.Equal(DisposalResult.NotEmpty, EmptyBoxDisposal.Dispose(FakeBox.Closed(items: 1), EmptyBoxMode.TrashOnly, bin));
            Assert.Equal(0, bin.StorageRequests + bin.TrashRequests);
        }

        [Fact]
        public void KeepMode_KeepsTheBox()
        {
            var bin = new FakeBin();
            Assert.Equal(DisposalResult.Kept, EmptyBoxDisposal.Dispose(FakeBox.Opened(items: 0), EmptyBoxMode.Keep, bin));
            Assert.Equal(0, bin.StorageRequests + bin.TrashRequests);
        }

        [Fact]
        public void BigEmptyBox_GoesIntoEmptyBoxStorage()
        {
            var bin = new FakeBin();
            Assert.Equal(DisposalResult.PutIntoEmptyBoxStorage,
                EmptyBoxDisposal.Dispose(FakeBox.Opened(items: 0, big: true), EmptyBoxMode.StorageThenTrash, bin));
            Assert.Equal(0, bin.TrashRequests);
        }

        [Fact]
        public void BigEmptyBox_StorageFull_GoesIntoTrash()
        {
            var bin = new FakeBin { HasEmptyBoxStorageSpace = false };
            Assert.Equal(DisposalResult.ThrownAway,
                EmptyBoxDisposal.Dispose(FakeBox.Opened(items: 0, big: true), EmptyBoxMode.StorageThenTrash, bin));
        }

        [Fact]
        public void SmallEmptyBox_NeverAsksTheStorage_BecauseTheGameOnlyAcceptsBigOnes()
        {
            var bin = new FakeBin();
            Assert.Equal(DisposalResult.ThrownAway,
                EmptyBoxDisposal.Dispose(FakeBox.Opened(items: 0, big: false), EmptyBoxMode.StorageThenTrash, bin));
            Assert.Equal(0, bin.StorageRequests);
        }

        [Fact]
        public void TrashOnly_NeverAsksTheStorage()
        {
            var bin = new FakeBin();
            Assert.Equal(DisposalResult.ThrownAway,
                EmptyBoxDisposal.Dispose(FakeBox.Opened(items: 0, big: true), EmptyBoxMode.TrashOnly, bin));
            Assert.Equal(0, bin.StorageRequests);
        }

        [Fact]
        public void NoTrashBin_BoxStays()
        {
            var bin = new FakeBin { HasEmptyBoxStorageSpace = false, HasTrashBin = false };
            Assert.Equal(DisposalResult.NoBinFound,
                EmptyBoxDisposal.Dispose(FakeBox.Opened(items: 0, big: true), EmptyBoxMode.StorageThenTrash, bin));
        }

        [Fact]
        public void MissingBinOrBox_DoesNotCrash()
        {
            Assert.Equal(DisposalResult.Kept, EmptyBoxDisposal.Dispose(FakeBox.Opened(items: 0), EmptyBoxMode.TrashOnly, null));
            Assert.Equal(DisposalResult.NotEmpty, EmptyBoxDisposal.Dispose(null, EmptyBoxMode.TrashOnly, new FakeBin()));
        }
    }

    /// <summary>Dispatch: which feature for which slot (W2).</summary>
    public class ShelfActionTests
    {
        [Fact]
        public void NoSlot_NothingHappens()
        {
            F6Outcome outcome = new ShelfAction(new FakeBin(), new RunJournal()).Run(null, new IDeliveryBox[0], Make.Origin, Make.Settings());
            Assert.Equal(Hint.None, outcome.Hint);
            Assert.Null(outcome.PlayerMessage);
            Assert.Contains("No shelf slot", outcome.Summary);
        }

        [Fact]
        public void OtherKindOfSlot_GivesNotAShelfHint()
        {
            var slot = FakeSlot.Sales();
            slot.Kind = SlotKind.Other;
            var box = FakeBox.Closed();

            F6Outcome outcome = Make.Run(slot, box);

            Assert.Equal(Hint.NotAShelf, outcome.Hint);
            Assert.Equal(PlayerMessages.NotAShelf, outcome.PlayerMessage);
            Assert.Equal(0, box.TotalCalls);
        }

        [Fact]
        public void SalesSlot_PutsItems_WarehouseSlot_StoresBoxes()
        {
            var salesBox = FakeBox.Closed();
            Make.Run(FakeSlot.Sales(), salesBox);
            Assert.True(salesBox.PutCalls > 0);
            Assert.Equal(0, salesBox.StoreCalls);

            var warehouseBox = FakeBox.Closed(big: true);
            Make.Run(FakeSlot.Warehouse(big: true), warehouseBox);
            Assert.Equal(1, warehouseBox.StoreCalls);
            Assert.Equal(0, warehouseBox.PutCalls);
        }

        [Fact]
        public void MissingSettings_UseDefaults()
        {
            var slot = FakeSlot.Sales(capacity: 2);
            F6Outcome outcome = new ShelfAction(new FakeBin(), null).Run(slot, new IDeliveryBox[] { FakeBox.Closed() }, Make.Origin, null);
            Assert.Equal(2, outcome.ItemsMoved);
        }

        [Fact]
        public void DisplayName_IsUsedForThePlayer_LogNameForTheLog()
        {
            var slot = FakeSlot.Sales();
            var action = new ShelfAction(new FakeBin(), new RunJournal(), id => "LogName", id => "Nice Name");

            F6Outcome outcome = action.Run(slot, new IDeliveryBox[0], Make.Origin, Make.Settings());

            Assert.Contains("Nice Name", outcome.PlayerMessage);
            Assert.DoesNotContain("LogName", outcome.PlayerMessage);
            Assert.Contains("LogName", outcome.Summary);
        }
    }
}
