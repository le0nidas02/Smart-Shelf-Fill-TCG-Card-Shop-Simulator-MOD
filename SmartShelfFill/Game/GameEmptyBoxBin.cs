using SmartShelfFill.Core;

namespace SmartShelfFill.Game
{
    /// <summary>
    /// Disposal in the game: empty box storage (InteractableEmptyBoxStorage) and trash bin (InteractableTrashBin).
    /// The logic (<see cref="EmptyBoxDisposal"/>) decides what is used; this class only makes the game calls.
    /// </summary>
    internal sealed class GameEmptyBoxBin : IEmptyBoxBin
    {
        public bool TryPutIntoEmptyBoxStorage(IDeliveryBox box)
        {
            InteractablePackagingBox_Item raw = ((GameBox)box).Box;

            foreach (InteractableEmptyBoxStorage storage in
                     UnityEngine.Object.FindObjectsByType<InteractableEmptyBoxStorage>(UnityEngine.FindObjectsSortMode.None))
            {
                if (storage == null || !storage.HasStorageSpace())
                    continue;

                int before = storage.GetBoxStoredCount();

                // StoreBox ignores boxes that were just opened ("toggling"), so reset that state first.
                raw.ResetToggleOpenClose();
                storage.StoreBox(raw, false);

                if (storage.GetBoxStoredCount() > before)
                    return true;
            }

            return false;
        }

        public bool TryThrowAway(IDeliveryBox box)
        {
            InteractableTrashBin trash = UnityEngine.Object.FindFirstObjectByType<InteractableTrashBin>();
            if (trash == null)
                return false;

            trash.DiscardBox(((GameBox)box).Box, false);
            return true;
        }
    }
}
