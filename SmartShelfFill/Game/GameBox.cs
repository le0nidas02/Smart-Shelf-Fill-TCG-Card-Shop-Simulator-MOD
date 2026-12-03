using System.Collections.Generic;
using SmartShelfFill.Core;

namespace SmartShelfFill.Game
{
    /// <summary>
    /// Connects a delivery box of the game (InteractablePackagingBox_Item) to the logic (<see cref="IDeliveryBox"/>).
    /// Forwarding only. Created anew for each key press and forgotten afterwards.
    /// Behaviour of the game methods: see docs/GAME-API.md, section "Verified behaviour".
    /// </summary>
    internal sealed class GameBox : IDeliveryBox
    {
        private readonly bool claimedByWorker;

        internal GameBox(InteractablePackagingBox_Item box, bool claimedByWorker)
        {
            Box = box;
            this.claimedByWorker = claimedByWorker;
        }

        internal InteractablePackagingBox_Item Box { get; }

        public int Product => (int)Box.GetItemType();

        public int ItemCount
        {
            get
            {
                ShelfCompartment content = GameFields.BoxContent(Box);
                return content != null ? content.GetItemCount() : 0;
            }
        }

        public int SpawnedItemObjects
        {
            get
            {
                ShelfCompartment content = GameFields.BoxContent(Box);
                List<Item> items = content != null ? GameFields.SpawnedItems(content) : null;
                return items != null ? items.Count : 0;
            }
        }

        public int FullItemCount => RestockManager.GetMaxItemCountInBox(Box.GetItemType(), IsBig);

        public bool IsBig => GameFields.BoxIsBig(Box);

        public bool IsOpen => Box.IsBoxOpened();

        public Position3 Position => GameConvert.ToPosition(Box.transform.position);

        public BoxAvailability Availability
        {
            get
            {
                if (Box == null || !Box.gameObject.activeInHierarchy || !Box.IsValidObject())
                    return BoxAvailability.Invalid;
                if (GameFields.BoxIsStored(Box))
                    return BoxAvailability.InWarehouse;
                if (Box.IsStoringIntoSlot() || !Box.CanPickup())
                    return BoxAvailability.Moving;
                if (GameFields.IsBeingHeld(Box))
                    return BoxAvailability.Carried;
                if (claimedByWorker)
                    return BoxAvailability.ClaimedByWorker;
                return BoxAvailability.Free;
            }
        }

        public bool IsOpenCloseLocked => Box.IsTogglingOpenClose();

        /// <summary>The same method the game's RestockManager calls when a box leaves the open/close queue.</summary>
        public void ReleaseOpenCloseLock() => Box.ResetToggleOpenClose();

        /// <summary>Opens like a worker (isPlayer: false). The first opening creates the item objects.</summary>
        public void Open() => Box.SetOpenCloseBox(true, false);

        /// <summary>Game click path for "box in hand -> sales slot": puts exactly one item into the slot.</summary>
        public void PutOneItemInto(IShelfSlot slot) => Box.DispenseItem(false, ((GameSlot)slot).Compartment);

        /// <summary>Game click path for "box in hand -> storage slot": the whole box flies into the slot.</summary>
        public void StoreInto(IShelfSlot slot) => Box.DispenseItem(false, ((GameSlot)slot).Compartment);
    }
}
