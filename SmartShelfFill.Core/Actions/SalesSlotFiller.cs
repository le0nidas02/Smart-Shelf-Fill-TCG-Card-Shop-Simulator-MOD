using System;
using System.Collections.Generic;

namespace SmartShelfFill.Core
{
    /// <summary>
    /// Feature 1: fills a sales slot with the product on its label until it is full.
    ///
    /// Same sequence as a worker in the game (verified in Worker.StateUpdate):
    ///   open box -> put items into the slot one by one -> dispose of the empty box -> next box.
    ///
    /// Safety rule L1 (against the endless-loop bug of Auto Store Boxes):
    ///   after EVERY step, exactly one item must have moved. If not: stop at once and never retry.
    ///   In addition there is a hard limit per key press.
    /// </summary>
    public sealed class SalesSlotFiller
    {
        /// <summary>Hard limit per key press, whatever the game reports.</summary>
        public const int MaxItemsPerPress = 500;

        private readonly IEmptyBoxBin bin;
        private readonly RunJournal journal;
        private readonly Func<int, string> productName;
        private readonly Func<int, string> displayName;

        /// <param name="productName">Product name for the log.</param>
        /// <param name="displayName">Product name for player messages; null = same as for the log.</param>
        public SalesSlotFiller(IEmptyBoxBin bin, RunJournal journal, Func<int, string> productName, Func<int, string> displayName = null)
        {
            this.bin = bin;
            this.journal = journal ?? new RunJournal();
            this.productName = productName ?? (id => id.ToString());
            this.displayName = displayName ?? this.productName;
        }

        public F6Outcome Fill(IShelfSlot slot, IEnumerable<IDeliveryBox> allBoxes, Position3 player, FillSettings settings)
        {
            settings = settings ?? new FillSettings();
            string product = productName(slot.Product);
            string what = $"{slot.Description} ({product})";

            // --- Preconditions ----------------------------------------------------------------------------
            if (slot.Product == ProductId.None)
                return F6Outcome.Skipped(Hint.NoLabel, $"{slot.Description} has no label and is never filled (SPEC S5).",
                    PlayerMessages.SalesSlotWithoutProduct);

            if (!slot.HasFreeSpace)
                return F6Outcome.Skipped(Hint.SlotFull, $"{what} is already full ({slot.Count}/{slot.Capacity}).",
                    PlayerMessages.SlotFull);

            if (!settings.UseLooseBoxes)
                return F6Outcome.Skipped(Hint.NoMatchingBox, "Loose boxes are turned off in the config (UseLooseBoxes = false).",
                    PlayerMessages.LooseBoxesTurnedOff);

            BoxSearch search = BoxSelection.ForSalesSlot(allBoxes, slot.Product, player);
            List<IDeliveryBox> boxes = search.Usable;
            journal.Add($"{what}: {slot.Count}/{slot.Capacity}, {boxes.Count} free matching box(es), " +
                        $"{search.ReservedByWorkers} used by workers");

            if (boxes.Count == 0)
            {
                string workers = search.ReservedByWorkers > 0
                    ? $" ({search.ReservedByWorkers} matching box(es) currently used by workers)"
                    : "";
                return F6Outcome.Skipped(Hint.NoMatchingBox, $"No free loose box of {product} found{workers}.",
                    PlayerMessages.NoBoxForSalesSlot(displayName(slot.Product), search));
            }

            // --- Fill -------------------------------------------------------------------------------------
            var outcome = new F6Outcome();
            int countBefore = slot.Count;

            for (int i = 0; i < boxes.Count; i++)
            {
                if (!slot.HasFreeSpace || outcome.Aborted)
                    break;

                IDeliveryBox box = boxes[i];
                journal.Add($"Box {i + 1}/{boxes.Count}: {box.ItemCount} item(s), {(box.IsOpen ? "open" : "closed")}");

                FillFromOneBox(slot, box, outcome);

                if (box.ItemCount <= 0)
                    DisposeEmptyBox(box, settings.EmptyBoxMode, outcome);
            }

            outcome.Summary = $"{what}: {outcome.ItemsMoved} item(s) from {outcome.BoxesUsed} box(es) put on the shelf " +
                              $"({countBefore} -> {slot.Count}/{slot.Capacity}), {outcome.BoxesDisposed} empty box(es) disposed of." +
                              (outcome.Aborted ? $" STOPPED: {outcome.AbortReason}." : "");

            if (outcome.ItemsMoved == 0 && !outcome.Aborted)
            {
                // Matching boxes existed, but none could be used right now (e.g. a box did not open).
                outcome.Hint = Hint.NoMatchingBox;
                outcome.PlayerMessage = PlayerMessages.BoxesNotUsableRightNow(displayName(slot.Product));
            }

            return outcome;
        }

        private void FillFromOneBox(IShelfSlot slot, IDeliveryBox box, F6Outcome outcome)
        {
            // Open like a worker (as non-player), so workers may keep using the box afterwards.
            if (!box.IsOpen)
            {
                // SPEC S16: a closed box can wait minutes in the game's open/close queue; release its lock first.
                if (box.IsOpenCloseLocked)
                {
                    box.ReleaseOpenCloseLock();
                    outcome.GameCalls++;
                    journal.Add("Box was waiting in the game's open/close queue -> lock released");
                }

                box.Open();
                outcome.GameCalls++;
            }

            if (!box.IsOpen)
            {
                journal.Add("Box could not be opened right now -> skipped");
                return;
            }

            bool usedThisBox = false;

            while (slot.HasFreeSpace && box.ItemCount > 0)
            {
                if (outcome.ItemsMoved >= MaxItemsPerPress)
                {
                    outcome.Abort($"limit of {MaxItemsPerPress} items per key press reached", journal);
                    break;
                }

                // Internally the game takes the first item object of the box. Without one it would throw.
                if (box.SpawnedItemObjects <= 0)
                {
                    journal.Add("Box reports items but contains no item objects -> skipped");
                    break;
                }

                int slotBefore = slot.Count;
                int boxBefore = box.ItemCount;

                box.PutOneItemInto(slot);
                outcome.GameCalls++;

                bool exactlyOneItemMoved = slot.Count == slotBefore + 1 && box.ItemCount == boxBefore - 1;
                if (!exactlyOneItemMoved)
                {
                    outcome.Abort($"the game did not put the item on the shelf (slot {slotBefore} -> {slot.Count}, " +
                                  $"box {boxBefore} -> {box.ItemCount})", journal);
                    break;
                }

                outcome.ItemsMoved++;
                usedThisBox = true;
            }

            if (usedThisBox)
                outcome.BoxesUsed++;
        }

        private void DisposeEmptyBox(IDeliveryBox box, EmptyBoxMode mode, F6Outcome outcome)
        {
            DisposalResult result = EmptyBoxDisposal.Dispose(box, mode, bin);
            journal.Add($"Empty box: {result}");

            if (result == DisposalResult.PutIntoEmptyBoxStorage || result == DisposalResult.ThrownAway)
                outcome.BoxesDisposed++;
        }
    }
}
