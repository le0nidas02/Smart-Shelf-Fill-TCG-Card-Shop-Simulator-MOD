using System;
using System.Collections.Generic;

namespace SmartShelfFill.Core
{
    /// <summary>
    /// What one press of the fill key does (SPEC W2), depending on the targeted slot:
    ///   sales slot   -> <see cref="SalesSlotFiller"/> (put items onto the shelf)
    ///   storage slot -> <see cref="WarehouseSlotFiller"/> (store full boxes)
    ///
    /// Keeps no game objects beyond the call (no memory leak possible, see MemoryTests).
    /// </summary>
    public sealed class ShelfAction
    {
        private readonly SalesSlotFiller sales;
        private readonly WarehouseSlotFiller warehouse;

        /// <param name="productName">Product name for the log (in the game: the enum name, unique).</param>
        /// <param name="displayName">Product name for player messages (in the game: as the game shows it). null = same as for the log.</param>
        public ShelfAction(IEmptyBoxBin bin, RunJournal journal,
            Func<int, string> productName = null, Func<int, string> displayName = null)
        {
            sales = new SalesSlotFiller(bin, journal, productName, displayName);
            warehouse = new WarehouseSlotFiller(journal, productName, displayName);
        }

        public F6Outcome Run(IShelfSlot slot, IEnumerable<IDeliveryBox> boxes, Position3 player, FillSettings settings)
        {
            if (slot == null)
                return F6Outcome.Skipped(Hint.None, "No shelf slot targeted.");

            switch (slot.Kind)
            {
                case SlotKind.Sales:
                    return sales.Fill(slot, boxes, player, settings);

                case SlotKind.Warehouse:
                    return warehouse.Fill(slot, boxes);

                default:
                    return F6Outcome.Skipped(Hint.NotAShelf, $"{slot.Description} belongs to neither a sales shelf nor a storage shelf.",
                        PlayerMessages.NotAShelf);
            }
        }
    }
}
