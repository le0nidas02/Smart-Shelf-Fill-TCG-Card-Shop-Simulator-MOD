namespace SmartShelfFill.Core
{
    /// <summary>Places in the shop where empty boxes can go: the empty box storage and the trash bin.</summary>
    public interface IEmptyBoxBin
    {
        /// <summary>
        /// Puts an empty big box into an empty box storage.
        /// Returns false if no empty box storage has free space or the game refused the box.
        /// </summary>
        bool TryPutIntoEmptyBoxStorage(IDeliveryBox box);

        /// <summary>Throws an empty box into a trash bin. Returns false if there is no trash bin.</summary>
        bool TryThrowAway(IDeliveryBox box);
    }
}
