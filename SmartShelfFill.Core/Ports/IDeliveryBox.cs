namespace SmartShelfFill.Core
{
    /// <summary>Whether a delivery box may be used right now (SPEC S14, W8).</summary>
    public enum BoxAvailability
    {
        /// <summary>Lying around loose; nobody is using it.</summary>
        Free,

        /// <summary>Stands in a storage shelf.</summary>
        InWarehouse,

        /// <summary>Currently flying (e.g. into storage).</summary>
        Moving,

        /// <summary>Carried by the player or a worker.</summary>
        Carried,

        /// <summary>A worker has chosen it as a target and is walking to it.</summary>
        ClaimedByWorker,

        /// <summary>Invalid or destroyed.</summary>
        Invalid
    }

    /// <summary>
    /// A delivery box as seen by the logic.
    /// In the mod it wraps the game's InteractablePackagingBox_Item (SmartShelfFill/Game/GameBox.cs),
    /// in the tests it is a fake (FakeBox).
    /// </summary>
    public interface IDeliveryBox
    {
        /// <summary>Product (EItemType as a number).</summary>
        int Product { get; }

        /// <summary>Number of items according to the game.</summary>
        int ItemCount { get; }

        /// <summary>
        /// Item objects that actually exist. The game creates them on the first opening;
        /// before that this is 0 although <see cref="ItemCount"/> is larger.
        /// </summary>
        int SpawnedItemObjects { get; }

        /// <summary>Number of items in a full box of this product and size.</summary>
        int FullItemCount { get; }

        bool IsBig { get; }

        bool IsOpen { get; }

        BoxAvailability Availability { get; }

        Position3 Position { get; }

        /// <summary>
        /// The game's open/close lock (m_IsTogglingOpenClose). The game sets it on every open or close and releases it
        /// through a global queue in RestockManager that handles only ONE box every 0.85 seconds. While it is set,
        /// opening is ignored. With many boxes in the queue a closed box can stay locked for minutes (SPEC S16).
        /// </summary>
        bool IsOpenCloseLocked { get; }

        /// <summary>Releases the open/close lock (in the game: ResetToggleOpenClose(), the method the queue itself calls).</summary>
        void ReleaseOpenCloseLock();

        /// <summary>Opens the box like a worker does (in the game: SetOpenCloseBox(true, isPlayer: false)).</summary>
        void Open();

        /// <summary>Puts one item into the sales slot (in the game: DispenseItem(isPlayer: false, slot)).</summary>
        void PutOneItemInto(IShelfSlot slot);

        /// <summary>Stores the whole box in the storage slot (in the game: DispenseItem(isPlayer: false, storageSlot)).</summary>
        void StoreInto(IShelfSlot slot);
    }
}
