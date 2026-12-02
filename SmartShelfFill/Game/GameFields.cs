using System;
using System.Collections.Generic;
using HarmonyLib;
using SmartShelfFill.Core;

namespace SmartShelfFill.Game
{
    /// <summary>
    /// All access to PRIVATE fields of the game in one place.
    ///
    /// Why: the game does not expose these values publicly, so they are read through Harmony "FieldRefs".
    ///  - Set up once at start-up (<see cref="Initialize"/>). If a field is missing (e.g. after a game update),
    ///    the self-test reports it clearly and the mod switches itself off instead of reading wrong values later.
    ///  - Only field accessors are stored here, NEVER game objects, so no memory leak is possible.
    /// </summary>
    internal static class GameFields
    {
        // Shelf slot (ShelfCompartment)
        internal static AccessTools.FieldRef<ShelfCompartment, int> ReservedSlots;
        internal static AccessTools.FieldRef<ShelfCompartment, List<Item>> SpawnedItems;
        internal static AccessTools.FieldRef<ShelfCompartment, Shelf> OwnerShelf;
        internal static AccessTools.FieldRef<ShelfCompartment, CardItemCombiShelf> OwnerCombiShelf;
        internal static AccessTools.FieldRef<ShelfCompartment, WarehouseShelf> OwnerWarehouseShelf;

        // Delivery box (InteractablePackagingBox_Item and its base class InteractableObject)
        internal static AccessTools.FieldRef<InteractablePackagingBox_Item, ShelfCompartment> BoxContent;
        internal static AccessTools.FieldRef<InteractablePackagingBox_Item, bool> BoxIsBig;
        internal static AccessTools.FieldRef<InteractablePackagingBox_Item, bool> BoxIsStored;
        internal static AccessTools.FieldRef<InteractableObject, bool> IsBeingHeld;

        // Workers
        internal static AccessTools.FieldRef<Worker, InteractablePackagingBox_Item> WorkerHeldBox;
        internal static AccessTools.FieldRef<Worker, InteractablePackagingBox_Item> WorkerLastStoredBox;

        // Player
        internal static AccessTools.FieldRef<InteractionPlayerController, InteractablePackagingBox_Item> PlayerHeldItemBox;
        internal static AccessTools.FieldRef<InteractionPlayerController, InteractablePackagingBox> PlayerHeldBox;
        internal static AccessTools.FieldRef<InteractionPlayerController, InteractableStorageCompartment> PlayerStorageCompartment;
        internal static readonly Dictionary<string, AccessTools.FieldRef<InteractionPlayerController, bool>> PlayerModes =
            new Dictionary<string, AccessTools.FieldRef<InteractionPlayerController, bool>>();

        /// <summary>Sets up all accessors. Returns readable problem messages; empty = everything is fine.</summary>
        internal static List<string> Initialize()
        {
            var problems = new List<string>();

            ReservedSlots = Bind<ShelfCompartment, int>("m_ReservedSlotCount", problems);
            SpawnedItems = Bind<ShelfCompartment, List<Item>>("m_StoredItemList", problems);
            OwnerShelf = Bind<ShelfCompartment, Shelf>("m_Shelf", problems);
            OwnerCombiShelf = Bind<ShelfCompartment, CardItemCombiShelf>("m_CardItemCombiShelf", problems);
            OwnerWarehouseShelf = Bind<ShelfCompartment, WarehouseShelf>("m_WarehouseShelf", problems);

            BoxContent = Bind<InteractablePackagingBox_Item, ShelfCompartment>("m_ItemCompartment", problems);
            BoxIsBig = Bind<InteractablePackagingBox_Item, bool>("m_IsBigBox", problems);
            BoxIsStored = Bind<InteractablePackagingBox_Item, bool>("m_IsStored", problems);
            IsBeingHeld = Bind<InteractableObject, bool>("m_IsBeingHold", problems);

            WorkerHeldBox = Bind<Worker, InteractablePackagingBox_Item>("m_CurrentHoldItemBox", problems);
            WorkerLastStoredBox = Bind<Worker, InteractablePackagingBox_Item>("m_LastStoredItemBox", problems);

            PlayerHeldItemBox = Bind<InteractionPlayerController, InteractablePackagingBox_Item>("m_CurrentHoldingItemBox", problems);
            PlayerHeldBox = Bind<InteractionPlayerController, InteractablePackagingBox>("m_CurrentHoldingBox", problems);
            PlayerStorageCompartment = Bind<InteractionPlayerController, InteractableStorageCompartment>("m_CurrentStorageCompartment", problems);

            PlayerModes.Clear();
            foreach (string modeField in PlayerGuard.BusyModeFields)
            {
                AccessTools.FieldRef<InteractionPlayerController, bool> read = Bind<InteractionPlayerController, bool>(modeField, problems);
                if (read != null)
                    PlayerModes[modeField] = read;
            }

            return problems;
        }

        private static AccessTools.FieldRef<TObject, TField> Bind<TObject, TField>(string fieldName, List<string> problems)
        {
            try
            {
                return AccessTools.FieldRefAccess<TObject, TField>(fieldName);
            }
            catch (Exception ex)
            {
                problems.Add($"{typeof(TObject).Name}.{fieldName} ({typeof(TField).Name}): {ex.GetType().Name}: {ex.Message}");
                return null;
            }
        }
    }
}
