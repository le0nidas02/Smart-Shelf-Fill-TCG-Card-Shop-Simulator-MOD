namespace SmartShelfFill.Core
{
    /// <summary>
    /// A shelf slot as seen by the logic.
    /// In the mod it wraps the game's ShelfCompartment (SmartShelfFill/Game/GameSlot.cs),
    /// in the tests it is a fake (SmartShelfFill.Tests/Fakes/Fakes.cs).
    /// </summary>
    public interface IShelfSlot
    {
        SlotKind Kind { get; }

        int Index { get; }

        /// <summary>Product on the label (EItemType as a number). <see cref="ProductId.None"/> means no label.</summary>
        int Product { get; }

        /// <summary>Sales slot: number of items. Storage slot: number of boxes.</summary>
        int Count { get; }

        /// <summary>Maximum number of items or boxes.</summary>
        int Capacity { get; }

        /// <summary>Places reserved for items or boxes that are currently flying into the slot.</summary>
        int Reserved { get; }

        /// <summary>Same rule as the game (HasEnoughSlot): Count + Reserved &lt; Capacity.</summary>
        bool HasFreeSpace { get; }

        /// <summary>Storage slots only: true if the slot holds big boxes.</summary>
        bool HoldsBigBoxes { get; }

        Position3 Position { get; }

        /// <summary>Short description for logs, e.g. "sales slot #0 in Shelf 'CabinetA88'".</summary>
        string Description { get; }
    }
}
