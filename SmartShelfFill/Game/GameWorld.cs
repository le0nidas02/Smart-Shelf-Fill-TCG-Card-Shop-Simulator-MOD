using System.Collections.Generic;
using System.Runtime.CompilerServices;
using SmartShelfFill.Core;

namespace SmartShelfFill.Game
{
    /// <summary>
    /// Reads the current state of the game world: player, targeted slot, all delivery boxes.
    /// Stores nothing between key presses.
    /// </summary>
    internal static class GameWorld
    {
        /// <summary>
        /// The player, or null (e.g. in the main menu). Never creates anything.
        ///  1. Through the game's singleton, but ONLY if it already exists: InstanceExist() has no side effect,
        ///     whereas CSingleton.Instance would otherwise create a new object. (The game itself uses this path 409 times.)
        ///  2. Otherwise search the scene (as in v0.3).
        /// Note: the field InteractionPlayerController.m_Instance is NEVER set by the game (bug in v0.4.0).
        /// </summary>
        /// <param name="source">"Singleton" or "scene search" (for debug logs).</param>
        internal static InteractionPlayerController FindPlayer(out string source)
        {
            InteractionPlayerController player = null;
            source = "-";

            if (CSingleton<InteractionPlayerController>.InstanceExist())
            {
                player = CSingleton<InteractionPlayerController>.Instance;
                source = "Singleton";
            }

            if (player == null)
            {
                player = UnityEngine.Object.FindFirstObjectByType<InteractionPlayerController>();
                source = "scene search";
            }

            return player != null ? player : null; // Unity: destroyed objects compare equal to null
        }

        internal static bool IsModeActive(InteractionPlayerController player, string modeField)
        {
            return player != null
                   && GameFields.PlayerModes.TryGetValue(modeField, out var read)
                   && read(player);
        }

        /// <summary>
        /// Is the day report open right now? The game opens it as soon as the player ends the day ("End Day")
        /// and closes it when the next day starts (IL v1.07: EndOfDayReportScreen.OpenScreen/CloseScreen, field m_IsActive).
        /// false while the screen does not exist (main menu, loading). Separate method (NoInlining), so a member missing
        /// after a game update arrives here as an exception.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool IsEndOfDayReportOpen()
        {
            return CSingleton<EndOfDayReportScreen>.InstanceExist() && EndOfDayReportScreen.IsActive();
        }

        /// <summary>
        /// The slot the game itself is targeting right now (also with empty hands and for modded shelves; in-game test 2026-12-01).
        /// </summary>
        /// <param name="source">"A1" = GetCurrentItemCompartment, "A2" = targeted storage slot.</param>
        internal static ShelfCompartment FindTargetCompartment(InteractionPlayerController player, out string source)
        {
            ShelfCompartment compartment = InteractionPlayerController.GetCurrentItemCompartment();
            if (compartment != null)
            {
                source = "A1";
                return compartment;
            }

            InteractableStorageCompartment storage = player != null ? GameFields.PlayerStorageCompartment(player) : null;
            if (storage != null)
            {
                compartment = storage.GetShelfCompartment();
                if (compartment != null)
                {
                    source = "A2";
                    return compartment;
                }
            }

            source = "-";
            return null;
        }

        /// <summary>
        /// All slots for "Restock all": item slots of all sales shelves (Shelf), item slots of the card/item combi shelves
        /// and all storage slots. The source is the ShelfManager's lists (shelves from Furniture Overhaul, Upstairs and
        /// Basement register there too, because they are real game shelves). Card display cases are excluded (SPEC S3).
        /// Empty if the ShelfManager does not exist (yet), e.g. in the main menu.
        /// </summary>
        internal static List<IShelfSlot> CollectAllSlots()
        {
            var slots = new List<IShelfSlot>();

            // Rule 14 (CLAUDE.md): the static ShelfManager methods use CSingleton.Instance internally.
            if (!CSingleton<ShelfManager>.InstanceExist())
                return slots;

            List<Shelf> shelves = ShelfManager.GetShelfList();
            if (shelves != null)
            {
                foreach (Shelf shelf in shelves)
                {
                    if (shelf != null)
                        AddSlots(slots, shelf.GetItemCompartmentList());
                }
            }

            List<CardItemCombiShelf> combiShelves = ShelfManager.GetCardItemCombiShelfList();
            if (combiShelves != null)
            {
                foreach (CardItemCombiShelf combiShelf in combiShelves)
                {
                    if (combiShelf != null)
                        AddSlots(slots, combiShelf.GetItemCompartmentList());
                }
            }

            ShelfManager manager = CSingleton<ShelfManager>.Instance;
            List<WarehouseShelf> warehouseShelves = manager != null ? manager.m_WarehouseShelfList : null;
            if (warehouseShelves != null)
            {
                foreach (WarehouseShelf warehouseShelf in warehouseShelves)
                {
                    List<InteractableStorageCompartment> storageCompartments = warehouseShelf != null
                        ? warehouseShelf.GetStorageCompartmentList()
                        : null;
                    if (storageCompartments == null)
                        continue;

                    foreach (InteractableStorageCompartment storage in storageCompartments)
                    {
                        if (storage != null)
                            AddSlot(slots, storage.GetShelfCompartment());
                    }
                }
            }

            return slots;
        }

        private static void AddSlots(List<IShelfSlot> slots, List<ShelfCompartment> compartments)
        {
            if (compartments == null)
                return;

            foreach (ShelfCompartment compartment in compartments)
                AddSlot(slots, compartment);
        }

        private static void AddSlot(List<IShelfSlot> slots, ShelfCompartment compartment)
        {
            if (compartment != null)
                slots.Add(new GameSlot(compartment));
        }

        /// <summary>All delivery boxes in the game, wrapped for the logic.</summary>
        internal static List<IDeliveryBox> CollectBoxes(InteractionPlayerController player)
        {
            var result = new List<IDeliveryBox>();
            List<InteractablePackagingBox_Item> all = RestockManager.GetItemPackagingBoxList();
            if (all == null)
                return result;

            HashSet<InteractablePackagingBox_Item> claimed = ClaimedBoxes(player);
            foreach (InteractablePackagingBox_Item box in all)
            {
                if (box != null)
                    result.Add(new GameBox(box, claimed.Contains(box)));
            }

            return result;
        }

        /// <summary>
        /// Boxes that workers are using or walking to, and the box in the player's hands.
        /// The game does not mark such boxes; workers recognise them through the same references
        /// (verified in Worker.AttemptFindBoxForRestock).
        /// </summary>
        private static HashSet<InteractablePackagingBox_Item> ClaimedBoxes(InteractionPlayerController player)
        {
            var claimed = new HashSet<InteractablePackagingBox_Item>();

            List<Worker> workers = WorkerManager.GetWorkerList();
            if (workers != null)
            {
                foreach (Worker worker in workers)
                {
                    if (worker == null)
                        continue;
                    AddIfAlive(claimed, worker.GetCurrentItemBox());
                    AddIfAlive(claimed, GameFields.WorkerHeldBox(worker));
                    AddIfAlive(claimed, GameFields.WorkerLastStoredBox(worker));
                }
            }

            if (player != null)
            {
                AddIfAlive(claimed, GameFields.PlayerHeldItemBox(player));
                AddIfAlive(claimed, GameFields.PlayerHeldBox(player) as InteractablePackagingBox_Item);
            }

            return claimed;
        }

        private static void AddIfAlive(HashSet<InteractablePackagingBox_Item> set, InteractablePackagingBox_Item box)
        {
            if (box != null)
                set.Add(box);
        }
    }
}
