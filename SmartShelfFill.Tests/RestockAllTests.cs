using System;
using System.Collections.Generic;
using System.Linq;
using SmartShelfFill.Core;
using Xunit;

namespace SmartShelfFill.Tests
{
    /// <summary>Feature 3 "Restock all" (SPEC A1-A8, test cases AT1-AT9).</summary>
    public class RestockAllTests
    {
        private static RestockAllRun NewRun(IEnumerable<IShelfSlot> slots, FakeBin bin = null, FillSettings settings = null)
        {
            return new RestockAllRun(RestockAllPlan.Order(slots, Make.Origin), settings ?? Make.Settings(), bin ?? new FakeBin(), new RunJournal());
        }

        /// <summary>Like the mod: one Step per "frame" until finished (with a limit against endless loops in the test).</summary>
        private static int RunToEnd(RestockAllRun run, IEnumerable<FakeBox> boxes)
        {
            int frames = 0;
            while (!run.IsFinished)
            {
                run.Step(boxes);
                frames++;
                Assert.True(frames < 10_000, "Restock all does not finish");
            }

            return frames;
        }

        [Fact]
        public void AT1_SalesSlotsFirst_ThenStorage()
        {
            // User request: "sales shelves first". Two full big boxes of product X:
            // the sales slot (4 places) takes 4 items from the first box; only the second, full box goes into storage.
            // (If storage went first, both boxes would be stored and the sales slot would stay empty.)
            var storage = FakeSlot.Warehouse(capacity: 4, big: true);
            var sales = FakeSlot.Sales(capacity: 4);
            var first = FakeBox.Closed(items: 8, big: true, distance: 1);
            var second = FakeBox.Closed(items: 8, big: true, distance: 2);

            RestockAllRun run = NewRun(new IShelfSlot[] { storage, sales });
            RunToEnd(run, new[] { first, second });

            Assert.Equal(4, sales.Count);
            Assert.Equal(4, run.Outcome.ItemsMoved);
            Assert.Equal(1, run.Outcome.BoxesStored);
            Assert.Equal(1, second.StoreCalls);
            Assert.Equal(0, first.StoreCalls);
        }

        [Fact]
        public void AT2_Plan_LeavesOutFullUnlabeledAndOtherSlots_AndPutsEmptiestFirst()
        {
            var full = FakeSlot.Sales(count: 10, capacity: 10);
            var unlabeled = FakeSlot.Sales(product: ProductId.None);
            var other = FakeSlot.Sales();
            other.Kind = SlotKind.Other;
            var halfFull = FakeSlot.Sales(count: 5, capacity: 10);
            var empty = FakeSlot.Sales(count: 0, capacity: 10);
            var storage = FakeSlot.Warehouse(count: 0, capacity: 2);

            List<IShelfSlot> plan = RestockAllPlan.Order(new IShelfSlot[] { storage, full, unlabeled, other, halfFull, empty }, Make.Origin);

            Assert.Equal(new IShelfSlot[] { empty, halfFull, storage }, plan);
        }

        [Fact]
        public void AT3_ScarceGoods_GoToTheEmptiestSlotFirst()
        {
            var almostFull = FakeSlot.Sales(count: 8, capacity: 10);
            var empty = FakeSlot.Sales(count: 0, capacity: 10);
            var onlyBox = FakeBox.Opened(items: 5);

            RestockAllRun run = NewRun(new IShelfSlot[] { almostFull, empty });
            RunToEnd(run, new[] { onlyBox });

            Assert.Equal(5, empty.Count);
            Assert.Equal(8, almostFull.Count);
            Assert.Equal(1, run.Outcome.SlotsWithoutBoxes);
        }

        [Fact]
        public void AT4_AtMostOneSlotWithWorkPerStep()
        {
            // So the game does not stall: at most one slot per frame in which boxes are really opened or items moved.
            var slots = Enumerable.Range(0, 3).Select(_ => FakeSlot.Sales(capacity: 4)).ToArray();
            var boxes = Enumerable.Range(0, 3).Select(i => FakeBox.Closed(items: 4, distance: i)).ToArray();

            RestockAllRun run = NewRun(slots);
            run.Step(boxes);

            Assert.Equal(1, slots.Count(slot => slot.Count > 0));
            Assert.False(run.IsFinished);

            int frames = 1 + RunToEnd(run, boxes);
            Assert.Equal(3, frames);
            Assert.All(slots, slot => Assert.Equal(4, slot.Count));
        }

        [Fact]
        public void AT5_SlotsWithoutWork_AreCheap_ManyPerStep()
        {
            // 30 slots without a matching box: no game call, so many per step (MaxSlotsPerStep), then finished.
            var slots = Enumerable.Range(0, 30).Select(_ => FakeSlot.Sales()).ToArray();

            RestockAllRun run = NewRun(slots);
            List<SlotResult> firstStep = run.Step(new FakeBox[0]);

            Assert.Equal(RestockAllRun.MaxSlotsPerStep, firstStep.Count);
            RunToEnd(run, new FakeBox[0]);
            Assert.Equal(30, run.Outcome.CheckedSlots);
            Assert.Equal(30, run.Outcome.SlotsWithoutBoxes);
            Assert.Equal("Restock all: no boxes for 30 slots.", run.Outcome.PlayerMessage);
        }

        [Fact]
        public void AT6_ThreeSafetyAborts_StopTheWholeRun()
        {
            // Every slot has its own box that the "game" refuses, so there is a safety stop per slot (L1).
            var slots = Enumerable.Range(0, 6).Select(i => FakeSlot.Sales(product: 1000 + i)).ToArray();
            var boxes = slots.Select(slot =>
            {
                FakeBox box = FakeBox.Closed(product: slot.Product);
                box.GameRejectsItems = true;
                return box;
            }).ToArray();

            RestockAllRun run = NewRun(slots);
            RunToEnd(run, boxes);

            Assert.True(run.Outcome.StoppedForSafety);
            Assert.Equal(RestockAllRun.MaxAbortedSlots, run.Outcome.AbortedSlots);
            Assert.Equal(RestockAllRun.MaxAbortedSlots, boxes.Count(box => box.PutCalls > 0));
            Assert.All(boxes, box => Assert.True(box.PutCalls <= 1, "retry after refusal"));
            Assert.Equal(PlayerMessages.RestockAllStoppedForSafety, run.Outcome.PlayerMessage);
        }

        [Fact]
        public void AT7_Cancel_StopsBeforeTheNextSlot()
        {
            var slots = Enumerable.Range(0, 3).Select(_ => FakeSlot.Sales(capacity: 4)).ToArray();
            var boxes = Enumerable.Range(0, 3).Select(i => FakeBox.Closed(items: 4, distance: i)).ToArray();

            RestockAllRun run = NewRun(slots);
            run.Step(boxes);
            run.Cancel();
            run.Step(boxes);

            Assert.True(run.IsFinished);
            Assert.True(run.Outcome.Cancelled);
            Assert.Equal(1, slots.Count(slot => slot.Count > 0));
            Assert.Equal("Restock stopped: 4 items and 0 boxes so far.", run.Outcome.PlayerMessage);
        }

        [Fact]
        public void AT8_NothingToDo()
        {
            RestockAllRun run = NewRun(new IShelfSlot[] { FakeSlot.Sales(count: 10, capacity: 10) });

            Assert.True(run.IsFinished);
            Assert.Empty(run.Step(new FakeBox[0]));
            Assert.Equal(PlayerMessages.RestockAllNothingToDo, PlayerMessages.RestockAllStarting(0));
            Assert.Equal("Restock all: nothing to do.", run.Outcome.PlayerMessage);
        }

        [Fact]
        public void AT9_ResultMessage_And_LogSummary()
        {
            var sales = FakeSlot.Sales(capacity: 3);
            var storage = FakeSlot.Warehouse(capacity: 2, big: true, product: Make.OtherProduct);
            var noBoxSlot = FakeSlot.Sales(product: 999);
            var forSales = FakeBox.Closed(items: 8);
            var forStorage = FakeBox.Closed(items: 8, big: true, product: Make.OtherProduct);

            RestockAllRun run = NewRun(new IShelfSlot[] { sales, storage, noBoxSlot });
            RunToEnd(run, new[] { forSales, forStorage });

            Assert.Equal("Restocked 3 items and 1 box. 1 slot had no boxes.", run.Outcome.PlayerMessage);
            Assert.Contains("3/3 slot(s) processed", run.Outcome.Summary);
            Assert.Contains("3 item(s)", run.Outcome.Summary);
        }

        [Fact]
        public void BoxesForSalesSlots_AreTakenNearTheSlot_NotNearThePlayer()
        {
            var farSlot = FakeSlot.Sales(capacity: 4);
            farSlot.Position = new Position3(100, 0, 0);
            var nearPlayer = FakeBox.Closed(items: 8, distance: 1);
            var nearSlot = FakeBox.Closed(items: 8, distance: 99);

            RestockAllRun run = NewRun(new IShelfSlot[] { farSlot });
            RunToEnd(run, new[] { nearPlayer, nearSlot });

            Assert.Equal(4, nearSlot.ItemCount);
            Assert.Equal(8, nearPlayer.ItemCount);
        }

        [Fact]
        public void Robustness_ManyRandomShops_AlwaysSafe()
        {
            for (int seed = 1; seed <= 300; seed++)
            {
                var rng = new Random(seed);
                var slots = new List<FakeSlot>();
                int slotCount = rng.Next(0, 15);
                for (int i = 0; i < slotCount; i++)
                {
                    bool storage = rng.Next(3) == 0;
                    int capacity = storage ? rng.Next(1, 5) : rng.Next(1, 20);
                    FakeSlot slot = storage
                        ? FakeSlot.Warehouse(count: rng.Next(0, capacity + 1), capacity: capacity, big: rng.Next(2) == 0, product: 1 + rng.Next(3))
                        : FakeSlot.Sales(count: rng.Next(0, capacity + 1), capacity: capacity, product: rng.Next(8) == 0 ? ProductId.None : 1 + rng.Next(3));
                    slot.AlwaysReportsFreeSpace = rng.Next(15) == 0;
                    slots.Add(slot);
                }

                var boxes = new List<FakeBox>();
                int boxCount = rng.Next(0, 30);
                for (int i = 0; i < boxCount; i++)
                {
                    int full = rng.Next(2) == 0 ? 8 : 10;
                    FakeBox box = rng.Next(3) == 0
                        ? FakeBox.Opened(rng.Next(0, full + 1), (float)rng.NextDouble() * 30, rng.Next(2) == 0, 1 + rng.Next(3), full)
                        : FakeBox.Closed(rng.Next(0, full + 1), (float)rng.NextDouble() * 30, rng.Next(2) == 0, 1 + rng.Next(3), full);
                    box.Availability = rng.Next(10) < 8 ? BoxAvailability.Free : (BoxAvailability)rng.Next(6);
                    box.InitialAvailability = box.Availability;
                    box.GameRejectsItems = rng.Next(25) == 0;
                    box.GameRejectsStoring = rng.Next(25) == 0;
                    boxes.Add(box);
                }

                int itemsBefore = boxes.Sum(box => box.ItemCount) + slots.Where(s => s.Kind == SlotKind.Sales).Sum(s => s.Count);
                Dictionary<FakeSlot, int> occupiedBefore = slots.ToDictionary(s => s, s => s.Count + s.Reserved);
                RestockAllRun run = NewRun(slots);

                Exception crash = Record.Exception(() => RunToEnd(run, boxes));

                string where = $"Seed {seed}";
                Assert.True(crash == null, $"{where}: {crash}");
                Assert.Equal(itemsBefore, boxes.Sum(box => box.ItemCount) + slots.Where(s => s.Kind == SlotKind.Sales).Sum(s => s.Count));
                Assert.True(run.Outcome.AbortedSlots <= RestockAllRun.MaxAbortedSlots, $"{where}: too many safety stops");
                Assert.All(boxes.Where(box => box.InitialAvailability != BoxAvailability.Free), box => Assert.Equal(0, box.TotalCalls));
                Assert.All(boxes.Where(box => box.StoreCalls > 0), box => Assert.True(box.ItemCount >= box.FullItemCount, $"{where}: partly used box stored"));
                Assert.All(slots.Where(s => !s.AlwaysReportsFreeSpace),
                    s => Assert.True(s.Count + s.Reserved <= Math.Max(s.Capacity, occupiedBefore[s]), $"{where}: slot overfilled"));
                Assert.False(string.IsNullOrWhiteSpace(run.Outcome.PlayerMessage));
            }
        }
    
        [Fact]
        public void AT10_BoxesInTheOpenCloseQueue_AreAllUsed()
        {
            // In game: only "one box worth" was restocked while many boxes waited in the game's open/close queue.
            var slots = Enumerable.Range(0, 5).Select(i => FakeSlot.Sales(capacity: 8)).ToList();
            var boxes = Enumerable.Range(0, 5).Select(i =>
            {
                FakeBox box = FakeBox.Closed(items: 8, distance: i + 1);
                box.IsOpenCloseLocked = true;
                return box;
            }).ToList();

            RestockAllRun run = NewRun(slots);
            RunToEnd(run, boxes);

            Assert.All(slots, slot => Assert.Equal(8, slot.Count));
            Assert.Equal(40, run.Outcome.ItemsMoved);
            Assert.Equal(0, run.Outcome.SlotsWithoutBoxes);
            Assert.All(boxes, box => Assert.Equal(1, box.ReleaseCalls));
        }
    }
}
