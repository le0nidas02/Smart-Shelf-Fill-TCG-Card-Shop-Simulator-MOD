using System.Collections.Generic;

namespace SmartShelfFill.Core
{
    /// <summary>
    /// Messages for the player. They appear as one line in the game's hint popup and say WHY nothing happened.
    /// English like the game texts (SPEC S11, R4).
    ///
    /// Up to v0.4.1 the mod only showed built-in game texts, e.g. "Box has no item in it" when no matching box was found.
    /// That was misleading because the game has no text for this case.
    /// </summary>
    public static class PlayerMessages
    {
        /// <summary>
        /// One line of the game's popup holds about 55-58 characters; longer text wraps (seen in v0.5.0).
        /// All fixed texts stay below this; texts with product names do too in normal cases.
        /// </summary>
        public const int LineLength = 58;

        /// <summary>Longer product names are cut at a word boundary ("Very long name...").</summary>
        public const int MaxProductNameLength = 32;

        public const string SlotFull = "This shelf slot is already full.";

        public const string SalesSlotWithoutProduct = "No product label here. Put the first item in by hand.";

        public const string StorageSlotWithoutProduct = "Empty storage slot. Store the first box by hand.";

        public const string NotAShelf = "This is not a sales or storage shelf.";

        public const string LooseBoxesTurnedOff = "Use Loose Boxes is turned off in the settings.";

        /// <summary>Safety stop (SPEC L1).</summary>
        public const string Stopped = "Stopped for safety. Details are in the mod's log.";

        /// <summary>Sales slot: no free, non-empty box with the product.</summary>
        public static string NoBoxForSalesSlot(string product, BoxSearch search)
        {
            return $"No box of {Shorten(product)} found{Reasons(search, storage: false)}.";
        }

        /// <summary>Storage slot: no free, full box with the product in the matching size.</summary>
        public static string NoBoxForStorageSlot(string product, BoxSearch search)
        {
            return $"No full box of {Shorten(product)} found{Reasons(search, storage: true)}.";
        }

        /// <summary>Matching boxes exist, but none could be used right now (e.g. still opening).</summary>
        public static string BoxesNotUsableRightNow(string product)
        {
            return $"Boxes of {Shorten(product)} can't be used right now. Try again.";
        }

        // ---- Restock all (feature 3) ---------------------------------------------------------------------

        public const string RestockAllNothingToDo = "Restock all: every slot is already full.";

        public const string RestockAllStoppedForSafety = "Restock all stopped for safety. See the log.";

        public const string RestockAllUnavailable = "Restock all is not available. See the log.";

        /// <summary>At the start: how many slots will be processed.</summary>
        public static string RestockAllStarting(int slots)
        {
            return slots <= 0 ? RestockAllNothingToDo : $"Restock all: filling {Count(slots, "slot", "slots")}... (press again to stop)";
        }

        /// <summary>At the automatic start at the end of the day (SPEC D5).</summary>
        public static string RestockAtDayEndStarting(int slots)
        {
            return $"End of day: restocking {Count(slots, "slot", "slots")}...";
        }

        /// <summary>At the end: what happened. Short, so it fits into one line.</summary>
        public static string RestockAllResult(RestockAllOutcome outcome)
        {
            if (outcome == null)
                return RestockAllNothingToDo;
            if (outcome.StoppedForSafety)
                return RestockAllStoppedForSafety;

            string done = $"{Count(outcome.ItemsMoved, "item", "items")} and {Count(outcome.BoxesStored, "box", "boxes")}";

            if (outcome.Cancelled)
                return $"Restock stopped: {done} so far.";

            if (outcome.ItemsMoved == 0 && outcome.BoxesStored == 0)
            {
                return outcome.SlotsWithoutBoxes > 0
                    ? $"Restock all: no boxes for {Count(outcome.SlotsWithoutBoxes, "slot", "slots")}."
                    : "Restock all: nothing to do.";
            }

            string missing = outcome.SlotsWithoutBoxes > 0
                ? $" {Count(outcome.SlotsWithoutBoxes, "slot", "slots")} had no boxes."
                : "";
            return $"Restocked {done}.{missing}";
        }

        /// <summary>"1 box" / "3 boxes".</summary>
        private static string Count(int number, string one, string many)
        {
            return number == 1 ? $"1 {one}" : $"{number} {many}";
        }

        /// <summary>Shortens long product names at a word boundary ("Very long name..."). Empty -> "this product".</summary>
        public static string Shorten(string product)
        {
            string name = string.IsNullOrWhiteSpace(product) ? "this product" : product.Trim();
            if (name.Length <= MaxProductNameLength)
                return name;

            int room = MaxProductNameLength - 3;
            string cut = name.Substring(0, room);
            int space = cut.LastIndexOf(' ');
            if (space >= room / 2 && name[room] != ' ')
                cut = cut.Substring(0, space); // do not cut in the middle of a word
            return cut.TrimEnd() + "...";
        }

        /// <summary>" (2 not full, 1 wrong size, 1 used by a worker)" or "".</summary>
        private static string Reasons(BoxSearch search, bool storage)
        {
            if (search == null)
                return "";

            var reasons = new List<string>();
            if (storage && search.PartlyUsed > 0)
                reasons.Add($"{search.PartlyUsed} not full");
            if (storage && search.OtherSize > 0)
                reasons.Add($"{search.OtherSize} wrong size");
            if (search.ReservedByWorkers == 1)
                reasons.Add("1 used by a worker");
            else if (search.ReservedByWorkers > 1)
                reasons.Add($"{search.ReservedByWorkers} used by workers");

            return reasons.Count == 0 ? "" : " (" + string.Join(", ", reasons) + ")";
        }
    }
}
