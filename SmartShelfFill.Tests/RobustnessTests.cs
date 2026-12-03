using System;
using System.Collections.Generic;
using System.Linq;
using SmartShelfFill.Core;
using Xunit;

namespace SmartShelfFill.Tests
{
    /// <summary>
    /// Stress test with thousands of random game situations, including deliberately "broken" game behaviour
    /// (slot always reports space, box does not open, game refuses, items without objects, ...).
    ///
    /// Checked every time:
    ///  - no crash (no exception),
    ///  - no retry after a failed step (SPEC L1),
    ///  - a slot is never overfilled,
    ///  - no items lost or duplicated,
    ///  - never touch a box that belongs to someone else (worker, storage, wrong product, ...; SPEC S14/W8),
    ///  - hard limits are respected.
    /// Every run is reproducible through its seed.
    /// </summary>
    public class RobustnessTests
    {
        private const int Scenarios = 3000;

        [Fact]
        public void ThousandsOfRandomSituations_AlwaysSafe()
        {
            for (int seed = 1; seed <= Scenarios; seed++)
                RunScenario(seed);
        }

        private static void RunScenario(int seed)
        {
            var rng = new Random(seed);
            FakeSlot slot = RandomSlot(rng);
            List<FakeBox> boxes = RandomBoxes(rng);
            var bin = new FakeBin { HasEmptyBoxStorageSpace = rng.Next(2) == 0, HasTrashBin = rng.Next(4) != 0 };
            var settings = new FillSettings { EmptyBoxMode = (EmptyBoxMode)rng.Next(3), UseLooseBoxes = rng.Next(10) != 0 };
            var journal = new RunJournal();

            int itemsInBoxesBefore = boxes.Sum(b => b.ItemCount);
            int slotCountBefore = slot.Count;
            int occupiedBefore = slot.Count + slot.Reserved;

            F6Outcome outcome = null;
            Exception crash = Record.Exception(() => outcome = new ShelfAction(bin, journal).Run(slot, boxes, Make.Origin, settings));

            string where = $"Seed {seed} ({slot.Kind}, capacity {slot.Capacity}, lies={slot.AlwaysReportsFreeSpace})";
            Assert.True(crash == null, $"{where}: exception {crash}");
            Assert.NotNull(outcome);
            Assert.True(journal.Count <= journal.Capacity, $"{where}: journal too large");

            // Every hint has a clear own text (S11); every safety stop tells the player
            if (outcome.Hint != Hint.None)
                Assert.False(string.IsNullOrWhiteSpace(outcome.PlayerMessage), $"{where}: hint {outcome.Hint} without text");
            if (outcome.Aborted)
                Assert.Equal(PlayerMessages.Stopped, outcome.PlayerMessage);

            // Never touch boxes that belong to others or are busy
            foreach (FakeBox box in boxes)
            {
                bool allowed = box.InitialAvailability == BoxAvailability.Free && box.Product == slot.Product && slot.Product != ProductId.None;
                if (!allowed)
                    Assert.True(box.TotalCalls == 0, $"{where}: foreign/busy box touched ({box.InitialAvailability}, product {box.Product})");
            }

            int putCalls = boxes.Sum(b => b.PutCalls);
            int storeCalls = boxes.Sum(b => b.StoreCalls);

            switch (slot.Kind)
            {
                case SlotKind.Sales:
                    Assert.Equal(0, storeCalls);
                    Assert.True(putCalls <= outcome.ItemsMoved + 1, $"{where}: {putCalls} attempts for {outcome.ItemsMoved} items -> retry!");
                    Assert.True(outcome.ItemsMoved <= SalesSlotFiller.MaxItemsPerPress, $"{where}: limit exceeded");
                    Assert.Equal(itemsInBoxesBefore, boxes.Sum(b => b.ItemCount) + outcome.ItemsMoved);
                    Assert.Equal(slotCountBefore + outcome.ItemsMoved, slot.Count);
                    if (!slot.AlwaysReportsFreeSpace)
                        Assert.True(slot.Count + slot.Reserved <= Math.Max(slot.Capacity, occupiedBefore), $"{where}: slot overfilled");
                    break;

                case SlotKind.Warehouse:
                    Assert.Equal(0, putCalls);
                    Assert.True(storeCalls <= outcome.BoxesStored + 1, $"{where}: retry while storing");
                    Assert.True(storeCalls <= Math.Max(1, slot.Capacity) + 1, $"{where}: too many store attempts");
                    Assert.True(boxes.All(b => b.OpenCalls == 0), $"{where}: box opened while storing");
                    Assert.True(boxes.Where(b => b.StoreCalls > 0).All(b => b.ItemCount >= b.FullItemCount),
                        $"{where}: partly used box stored (W3: full boxes only)");
                    if (!slot.AlwaysReportsFreeSpace)
                        Assert.True(slot.Count + slot.Reserved <= Math.Max(slot.Capacity, occupiedBefore), $"{where}: storage slot overfilled");
                    break;

                default:
                    Assert.Equal(0, putCalls + storeCalls);
                    break;
            }
        }

        private static FakeSlot RandomSlot(Random rng)
        {
            int kindRoll = rng.Next(20);
            SlotKind kind = kindRoll < 9 ? SlotKind.Sales : kindRoll < 18 ? SlotKind.Warehouse : SlotKind.Other;
            int capacity = kind == SlotKind.Warehouse ? rng.Next(0, 7) : rng.Next(0, 25);
            int count = capacity == 0 ? 0 : rng.Next(0, capacity + 1);
            int reserved = rng.Next(0, Math.Max(0, capacity - count) + 1);

            return new FakeSlot
            {
                Kind = kind,
                Product = rng.Next(10) == 0 ? ProductId.None : 1 + rng.Next(3),
                Capacity = capacity,
                Count = count,
                Reserved = reserved,
                HoldsBigBoxes = rng.Next(2) == 0,
                AlwaysReportsFreeSpace = rng.Next(10) == 0,
                Position = new Position3((float)rng.NextDouble() * 30, 0, (float)rng.NextDouble() * 30)
            };
        }

        private static List<FakeBox> RandomBoxes(Random rng)
        {
            var boxes = new List<FakeBox>();
            int count = rng.Next(0, 26);
            for (int i = 0; i < count; i++)
            {
                int full = rng.Next(2) == 0 ? 8 : 10;
                int items = rng.Next(0, full + 1);
                bool open = rng.Next(3) == 0;
                FakeBox box = open
                    ? FakeBox.Opened(items, (float)rng.NextDouble() * 30, rng.Next(2) == 0, 1 + rng.Next(3), full)
                    : FakeBox.Closed(items, (float)rng.NextDouble() * 30, rng.Next(2) == 0, 1 + rng.Next(3), full);

                if (open && rng.Next(20) == 0)
                    box.SpawnedItemObjects = 0; // the game reports items but has no objects

                box.Availability = rng.Next(10) < 7 ? BoxAvailability.Free : (BoxAvailability)rng.Next(6);
                box.InitialAvailability = box.Availability;
                box.CannotOpen = rng.Next(20) == 0;
                box.IsOpenCloseLocked = rng.Next(4) == 0; // waiting in the game's open/close queue (S16)
                box.GameRejectsItems = rng.Next(20) == 0;
                box.GameRejectsStoring = rng.Next(20) == 0;
                boxes.Add(box);
            }

            return boxes;
        }
    }
}
