using System;
using System.Collections.Generic;
using System.Linq;

namespace SmartShelfFill.Core
{
    /// <summary>
    /// Feature 3 "Restock all" (SPEC A1-A8): fills all sales slots, then all storage slots with full boxes.
    ///
    /// Order (<see cref="RestockAllPlan"/>):
    ///   1. all sales slots, 2. all storage slots. Within each group the emptiest slot first (when stock is short,
    ///   empty slots get something first); on a tie, the slot nearest to the player.
    /// Execution (<see cref="RestockAllRun"/>): each <see cref="RestockAllRun.Step"/> handles at most ONE slot with real
    ///   work (game calls), plus slots with nothing to do. The mod calls Step once per frame, so the game does not
    ///   stall when dozens of boxes are opened.
    /// Every slot goes through the same path as the fill key (<see cref="ShelfAction"/>), with all safety rules (L1).
    /// In addition, the whole run stops after <see cref="RestockAllRun.MaxAbortedSlots"/> safety stops.
    /// </summary>
    public static class RestockAllPlan
    {
        /// <summary>Upper limit for the number of slots per run (a safeguard only; a shop has far fewer).</summary>
        public const int MaxSlots = 5000;

        /// <summary>
        /// Slots in processing order. Slots without a product, full slots and slots that belong to neither a sales shelf
        /// nor a storage shelf are left out.
        /// </summary>
        public static List<IShelfSlot> Order(IEnumerable<IShelfSlot> slots, Position3 player)
        {
            if (slots == null)
                return new List<IShelfSlot>();

            return slots
                .Where(slot => slot != null && slot.Kind != SlotKind.Other && slot.Product != ProductId.None && slot.HasFreeSpace)
                .OrderBy(slot => slot.Kind == SlotKind.Sales ? 0 : 1)
                .ThenBy(slot => FillRatio(slot))
                .ThenBy(slot => Position3.Distance(slot.Position, player))
                .Take(MaxSlots)
                .ToList();
        }

        /// <summary>0 = empty, 1 = full (items or boxes, plus those currently flying in).</summary>
        private static double FillRatio(IShelfSlot slot)
        {
            return (double)(slot.Count + slot.Reserved) / Math.Max(1, slot.Capacity);
        }
    }

    /// <summary>One processed slot during "Restock all" (for the log).</summary>
    public sealed class SlotResult
    {
        public SlotResult(IShelfSlot slot, F6Outcome outcome)
        {
            Slot = slot;
            Outcome = outcome;
        }

        public IShelfSlot Slot { get; }

        public F6Outcome Outcome { get; }
    }

    /// <summary>Totals of one "Restock all" run.</summary>
    public sealed class RestockAllOutcome
    {
        /// <summary>Slots with space and a product that were planned.</summary>
        public int PlannedSlots { get; internal set; }

        /// <summary>Of those, actually processed (fewer when stopped).</summary>
        public int CheckedSlots { get; internal set; }

        public int SalesSlotsFilled { get; internal set; }

        public int ItemsMoved { get; internal set; }

        public int StorageSlotsFilled { get; internal set; }

        public int BoxesStored { get; internal set; }

        public int BoxesDisposed { get; internal set; }

        /// <summary>Slots for which no matching box was lying around.</summary>
        public int SlotsWithoutBoxes { get; internal set; }

        /// <summary>Slots with a safety stop (SPEC L1).</summary>
        public int AbortedSlots { get; internal set; }

        /// <summary>Too many safety stops: the run was stopped.</summary>
        public bool StoppedForSafety { get; internal set; }

        /// <summary>Cancelled by the player (key pressed again) or the mod was disabled.</summary>
        public bool Cancelled { get; internal set; }

        /// <summary>One readable line for the log.</summary>
        public string Summary =>
            $"{CheckedSlots}/{PlannedSlots} slot(s) processed: {ItemsMoved} item(s) into {SalesSlotsFilled} sales slot(s), " +
            $"{BoxesStored} box(es) into {StorageSlotsFilled} storage slot(s), {BoxesDisposed} empty box(es) disposed of, " +
            $"{SlotsWithoutBoxes} slot(s) without a matching box" +
            (AbortedSlots > 0 ? $", {AbortedSlots} safety stop(s)" : "") +
            (StoppedForSafety ? ". STOPPED: too many safety stops" : Cancelled ? ". Cancelled" : "") + ".";

        /// <summary>Message for the player at the end (English, one line).</summary>
        public string PlayerMessage => PlayerMessages.RestockAllResult(this);
    }

    /// <summary>
    /// A running "Restock all" pass. It keeps the slots only until the run ends (a few seconds);
    /// afterwards the mod drops the object (CLAUDE.md rule 12).
    /// </summary>
    public sealed class RestockAllRun
    {
        /// <summary>After this many slots with a safety stop, the whole run stops.</summary>
        public const int MaxAbortedSlots = 3;

        /// <summary>At most this many slots per step (slots without work are cheap; a slot with work ends the step).</summary>
        public const int MaxSlotsPerStep = 25;

        private readonly List<IShelfSlot> slots;
        private readonly FillSettings settings;
        private readonly ShelfAction action;
        private int next;

        /// <param name="orderedSlots">Slots in processing order (<see cref="RestockAllPlan.Order"/>).</param>
        public RestockAllRun(IEnumerable<IShelfSlot> orderedSlots, FillSettings settings, IEmptyBoxBin bin, RunJournal journal,
            Func<int, string> productName = null, Func<int, string> displayName = null)
        {
            slots = orderedSlots == null ? new List<IShelfSlot>() : orderedSlots.Where(slot => slot != null).ToList();
            this.settings = settings ?? new FillSettings();
            action = new ShelfAction(bin, journal, productName, displayName);
            Outcome = new RestockAllOutcome { PlannedSlots = slots.Count };
        }

        public RestockAllOutcome Outcome { get; }

        public bool IsFinished => next >= slots.Count || Outcome.StoppedForSafety || Outcome.Cancelled;

        /// <summary>
        /// Processes the next slots until one slot had real work (game calls) or <see cref="MaxSlotsPerStep"/> is reached.
        /// <paramref name="boxes"/> = all delivery boxes, freshly collected (state and worker claims change between frames).
        /// For sales slots, boxes are chosen by distance to the SLOT (not to the player).
        /// </summary>
        public List<SlotResult> Step(IEnumerable<IDeliveryBox> boxes)
        {
            var results = new List<SlotResult>();
            if (IsFinished)
                return results;

            List<IDeliveryBox> boxList = boxes == null ? new List<IDeliveryBox>() : boxes.Where(box => box != null).ToList();

            for (int looked = 0; looked < MaxSlotsPerStep && !IsFinished; looked++)
            {
                IShelfSlot slot = slots[next];
                next++;

                F6Outcome outcome = action.Run(slot, boxList, slot.Position, settings);
                Count(outcome);
                results.Add(new SlotResult(slot, outcome));

                if (outcome.GameCalls > 0)
                    break; // one slot with work per frame
            }

            return results;
        }

        /// <summary>Cancels the run (key pressed again, mod disabled, save changed).</summary>
        public void Cancel()
        {
            if (!IsFinished)
                Outcome.Cancelled = true;
        }

        private void Count(F6Outcome outcome)
        {
            Outcome.CheckedSlots++;
            Outcome.ItemsMoved += outcome.ItemsMoved;
            Outcome.BoxesStored += outcome.BoxesStored;
            Outcome.BoxesDisposed += outcome.BoxesDisposed;

            if (outcome.ItemsMoved > 0)
                Outcome.SalesSlotsFilled++;
            if (outcome.BoxesStored > 0)
                Outcome.StorageSlotsFilled++;
            if (outcome.Hint == Hint.NoMatchingBox)
                Outcome.SlotsWithoutBoxes++;

            if (outcome.Aborted)
            {
                Outcome.AbortedSlots++;
                if (Outcome.AbortedSlots >= MaxAbortedSlots)
                    Outcome.StoppedForSafety = true;
            }
        }
    }
}
