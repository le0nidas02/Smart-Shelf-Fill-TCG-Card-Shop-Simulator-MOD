using System.Collections.Generic;
using SmartShelfFill.Core;

namespace SmartShelfFill.Tests
{
    /// <summary>Shared values and helpers for all tests.</summary>
    public static class Make
    {
        public const int Product = 100;
        public const int OtherProduct = 200;

        public static Position3 Origin => new Position3(0, 0, 0);

        public static FillSettings Settings(EmptyBoxMode mode = EmptyBoxMode.StorageThenTrash, bool useLooseBoxes = true)
        {
            return new FillSettings { EmptyBoxMode = mode, UseLooseBoxes = useLooseBoxes };
        }

        public static F6Outcome Run(FakeSlot slot, params FakeBox[] boxes)
        {
            return Run(slot, new FakeBin(), Settings(), boxes);
        }

        public static F6Outcome Run(FakeSlot slot, FakeBin bin, FillSettings settings, params FakeBox[] boxes)
        {
            return new ShelfAction(bin, new RunJournal()).Run(slot, boxes, Origin, settings);
        }
    }

    /// <summary>
    /// Fake shelf slot. Behaves like the game's ShelfCompartment:
    /// there is space while Count + Reserved &lt; Capacity (HasEnoughSlot).
    /// </summary>
    public sealed class FakeSlot : IShelfSlot
    {
        public SlotKind Kind { get; set; } = SlotKind.Sales;
        public int Index { get; set; }
        public int Product { get; set; } = Make.Product;
        public int Count { get; set; }
        public int Capacity { get; set; } = 10;
        public int Reserved { get; set; }
        public bool HoldsBigBoxes { get; set; }
        public Position3 Position { get; set; }
        public string Description => $"test slot #{Index}";

        /// <summary>Test switch: the "game" always claims there is space (simulates misbehaviour).</summary>
        public bool AlwaysReportsFreeSpace { get; set; }

        public bool HasFreeSpace => AlwaysReportsFreeSpace || Count + Reserved < Capacity;

        public static FakeSlot Sales(int count = 0, int capacity = 10, int product = Make.Product)
        {
            return new FakeSlot { Kind = SlotKind.Sales, Count = count, Capacity = capacity, Product = product };
        }

        public static FakeSlot Warehouse(int count = 0, int capacity = 2, bool big = true, int product = Make.Product)
        {
            return new FakeSlot { Kind = SlotKind.Warehouse, Count = count, Capacity = capacity, HoldsBigBoxes = big, Product = product };
        }
    }

    /// <summary>
    /// Fake delivery box. Behaves like the verified game methods (docs/GAME-API.md):
    ///  - item objects are only created on the first opening.
    ///  - PutOneItemInto puts exactly one item into the slot, only if the box is open and the slot reports space.
    ///  - StoreInto closes an open box, reserves a place in the storage slot, then the box "flies".
    /// Counts every call, so tests can check that nothing is retried or touched without permission.
    /// </summary>
    public sealed class FakeBox : IDeliveryBox
    {
        private bool itemsSpawned;

        public int Product { get; set; } = Make.Product;
        public int ItemCount { get; set; } = 8;
        public int SpawnedItemObjects { get; set; }
        public int FullItemCount { get; set; } = 8;
        public bool IsBig { get; set; }
        public bool IsOpen { get; set; }
        public BoxAvailability Availability { get; set; } = BoxAvailability.Free;
        public Position3 Position { get; set; }

        // Test switches for misbehaviour of the "game"
        public bool CannotOpen { get; set; }

        /// <summary>Like the game's open/close lock: Open() is ignored until ReleaseOpenCloseLock() is called.</summary>
        public bool IsOpenCloseLocked { get; set; }
        public bool GameRejectsItems { get; set; }
        public bool GameRejectsStoring { get; set; }

        // Counters
        public int OpenCalls { get; private set; }
        public int PutCalls { get; private set; }
        public int StoreCalls { get; private set; }
        public int ReleaseCalls { get; private set; }
        public int TotalCalls => OpenCalls + PutCalls + StoreCalls + ReleaseCalls;

        /// <summary>Availability before the test (Availability can change through StoreInto).</summary>
        public BoxAvailability InitialAvailability { get; set; } = BoxAvailability.Free;

        public void ReleaseOpenCloseLock()
        {
            ReleaseCalls++;
            IsOpenCloseLocked = false;
        }

        public void Open()
        {
            OpenCalls++;
            if (CannotOpen || IsOpenCloseLocked)
                return;

            if (!IsOpen && !itemsSpawned)
            {
                SpawnedItemObjects = ItemCount;
                itemsSpawned = true;
            }

            IsOpen = true;
        }

        public void PutOneItemInto(IShelfSlot slot)
        {
            PutCalls++;
            var target = (FakeSlot)slot;
            if (GameRejectsItems || !IsOpen || ItemCount <= 0 || SpawnedItemObjects <= 0 || !target.HasFreeSpace)
                return;

            target.Count++;
            ItemCount--;
            SpawnedItemObjects--;
        }

        public void StoreInto(IShelfSlot slot)
        {
            StoreCalls++;
            var target = (FakeSlot)slot;
            if (GameRejectsStoring || ItemCount <= 0 || !target.HasFreeSpace)
                return;

            // Like DispenseItem in the game (v1.07): an open box is closed before it is stored.
            IsOpen = false;
            target.Reserved++;
            Availability = BoxAvailability.Moving;
        }

        /// <summary>Closed box (items not created yet).</summary>
        public static FakeBox Closed(int items = 8, float distance = 1f, bool big = false, int product = Make.Product, int full = 8)
        {
            return new FakeBox
            {
                Product = product,
                ItemCount = items,
                FullItemCount = full,
                IsBig = big,
                IsOpen = false,
                SpawnedItemObjects = 0,
                Position = new Position3(distance, 0, 0)
            };
        }

        /// <summary>Box that was already opened (items exist).</summary>
        public static FakeBox Opened(int items, float distance = 1f, bool big = false, int product = Make.Product, int full = 8)
        {
            FakeBox box = Closed(items, distance, big, product, full);
            box.IsOpen = true;
            box.SpawnedItemObjects = items;
            box.itemsSpawned = true;
            return box;
        }
    }

    /// <summary>Fake empty box storage and trash bin.</summary>
    public sealed class FakeBin : IEmptyBoxBin
    {
        public bool HasEmptyBoxStorageSpace { get; set; } = true;
        public bool HasTrashBin { get; set; } = true;

        /// <summary>false = does not remember the boxes (for memory tests).</summary>
        public bool KeepReferences { get; set; } = true;

        public List<IDeliveryBox> Stored { get; } = new List<IDeliveryBox>();
        public List<IDeliveryBox> Trashed { get; } = new List<IDeliveryBox>();
        public int StorageRequests { get; private set; }
        public int TrashRequests { get; private set; }

        public bool TryPutIntoEmptyBoxStorage(IDeliveryBox box)
        {
            StorageRequests++;
            if (!HasEmptyBoxStorageSpace)
                return false;
            if (KeepReferences)
                Stored.Add(box);
            return true;
        }

        public bool TryThrowAway(IDeliveryBox box)
        {
            TrashRequests++;
            if (!HasTrashBin)
                return false;
            if (KeepReferences)
                Trashed.Add(box);
            return true;
        }
    }

    /// <summary>Run marker kept in memory instead of a file.</summary>
    public sealed class InMemoryMarkerStore : IMarkerStore
    {
        public string Content { get; set; }
        public bool Broken { get; set; }

        public void Write(string content)
        {
            if (Broken)
                throw new System.IO.IOException("Disk full (simulated)");
            Content = content;
        }

        public string ReadAndDelete()
        {
            if (Broken)
                throw new System.IO.IOException("Access denied (simulated)");
            string content = Content;
            Content = null;
            return content;
        }
    }
}
