namespace SmartShelfFill.Core
{
    public enum DisposalResult
    {
        /// <summary>The box is not empty and is never disposed of.</summary>
        NotEmpty,

        /// <summary>Left where it is (setting "Keep").</summary>
        Kept,

        PutIntoEmptyBoxStorage,

        ThrownAway,

        /// <summary>Neither an empty box storage nor a trash bin is available; the box stays where it is.</summary>
        NoBinFound
    }

    /// <summary>
    /// Disposes of empty boxes the way a worker does (SPEC S10).
    /// The game's empty box storage only accepts big boxes (verified in InteractableEmptyBoxStorage.StoreBox),
    /// so small boxes always go into the trash bin.
    /// </summary>
    public static class EmptyBoxDisposal
    {
        public static DisposalResult Dispose(IDeliveryBox box, EmptyBoxMode mode, IEmptyBoxBin bin)
        {
            if (box == null || box.ItemCount > 0)
                return DisposalResult.NotEmpty;

            if (mode == EmptyBoxMode.Keep || bin == null)
                return DisposalResult.Kept;

            if (mode == EmptyBoxMode.StorageThenTrash && box.IsBig && bin.TryPutIntoEmptyBoxStorage(box))
                return DisposalResult.PutIntoEmptyBoxStorage;

            return bin.TryThrowAway(box) ? DisposalResult.ThrownAway : DisposalResult.NoBinFound;
        }
    }
}
