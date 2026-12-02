using System;
using System.Collections.Generic;

namespace SmartShelfFill.Core
{
    /// <summary>
    /// Feature 2: fills a storage slot with matching full boxes until it is full (SPEC W1-W9).
    ///
    /// In the game this is the same path as "box in hand + click on the storage slot" (DispenseItem):
    /// the game closes an open box by itself. The box reserves a place immediately and flies into the slot;
    /// afterwards it becomes a data record.
    ///
    /// Safety rule L1: after every step the occupancy (boxes + reserved places) must have increased,
    /// otherwise stop at once. At most capacity + 1 attempts per key press.
    /// </summary>
    public sealed class WarehouseSlotFiller
    {
        private readonly RunJournal journal;
        private readonly Func<int, string> productName;
        private readonly Func<int, string> displayName;

        /// <param name="productName">Product name for the log.</param>
        /// <param name="displayName">Product name for player messages; null = same as for the log.</param>
        public WarehouseSlotFiller(RunJournal journal, Func<int, string> productName, Func<int, string> displayName = null)
        {
            this.journal = journal ?? new RunJournal();
            this.productName = productName ?? (id => id.ToString());
            this.displayName = displayName ?? this.productName;
        }

        public F6Outcome Fill(IShelfSlot slot, IEnumerable<IDeliveryBox> allBoxes)
        {
            string product = productName(slot.Product);
            string what = $"{slot.Description} ({product})";

            // --- Preconditions ----------------------------------------------------------------------------
            if (slot.Product == ProductId.None)
                return F6Outcome.Skipped(Hint.NoLabel,
                    $"{slot.Description} has no product and is skipped (SPEC W4). Store the first box by hand.",
                    PlayerMessages.StorageSlotWithoutProduct);

            if (!slot.HasFreeSpace)
                return F6Outcome.Skipped(Hint.SlotFull, $"{what} is already full ({Occupied(slot)}/{slot.Capacity}).",
                    PlayerMessages.SlotFull);

            BoxSearch search = BoxSelection.ForWarehouseSlot(allBoxes, slot);
            List<IDeliveryBox> boxes = search.Usable;
            journal.Add($"{what}: occupied {Occupied(slot)}/{slot.Capacity}, {boxes.Count} full matching box(es), " +
                        $"{search.PartlyUsed} not full, {search.OtherSize} other size, {search.ReservedByWorkers} used by workers");

            if (boxes.Count == 0)
            {
                return F6Outcome.Skipped(Hint.NoMatchingBox,
                    $"No full loose box of {product} in the matching size found{LogReasons(search)}.",
                    PlayerMessages.NoBoxForStorageSlot(displayName(slot.Product), search));
            }

            // --- Store ------------------------------------------------------------------------------------
            var outcome = new F6Outcome();
            int maxAttempts = Math.Max(1, slot.Capacity) + 1;
            int attempts = 0;

            foreach (IDeliveryBox box in boxes)
            {
                if (!slot.HasFreeSpace)
                    break;

                if (attempts >= maxAttempts)
                {
                    outcome.Abort($"limit of {maxAttempts} attempts reached", journal);
                    break;
                }

                bool wasOpen = box.IsOpen;
                int before = Occupied(slot);
                box.StoreInto(slot);
                attempts++;
                outcome.GameCalls++;

                if (Occupied(slot) <= before)
                {
                    outcome.Abort($"storage slot did not accept the box (occupancy {before} -> {Occupied(slot)})", journal);
                    break;
                }

                outcome.BoxesStored++;
                journal.Add($"Box stored{(wasOpen ? " (was open, closed by the game)" : "")}, " +
                            $"occupancy now {Occupied(slot)}/{slot.Capacity}");
            }

            outcome.Summary = $"{what}: {outcome.BoxesStored} box(es) stored, occupied {Occupied(slot)}/{slot.Capacity}." +
                              (outcome.Aborted ? $" STOPPED: {outcome.AbortReason}." : "");

            if (outcome.BoxesStored == 0 && !outcome.Aborted)
            {
                outcome.Hint = Hint.NoMatchingBox;
                outcome.PlayerMessage = PlayerMessages.BoxesNotUsableRightNow(displayName(slot.Product));
            }

            return outcome;
        }

        /// <summary>Boxes in the slot + places for boxes currently flying in (the game counts the same way).</summary>
        private static int Occupied(IShelfSlot slot) => slot.Count + slot.Reserved;

        /// <summary>" (2 not full, 1 other size, 1 used by workers)" or "" for the log.</summary>
        private static string LogReasons(BoxSearch search)
        {
            var reasons = new List<string>();
            if (search.PartlyUsed > 0)
                reasons.Add($"{search.PartlyUsed} not full");
            if (search.OtherSize > 0)
                reasons.Add($"{search.OtherSize} other size");
            if (search.ReservedByWorkers > 0)
                reasons.Add($"{search.ReservedByWorkers} used by workers");

            return reasons.Count == 0 ? "" : " (" + string.Join(", ", reasons) + ")";
        }
    }
}
