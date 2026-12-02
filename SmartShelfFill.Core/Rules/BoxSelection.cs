using System.Collections.Generic;
using System.Linq;

namespace SmartShelfFill.Core
{
    /// <summary>
    /// Which delivery boxes are eligible, and in which order are they used?
    /// SPEC S7, S8, S14 (sales slot) and W3, W5, W8 (storage slot).
    /// The result (<see cref="BoxSearch"/>) also counts why boxes with the product are NOT used.
    /// </summary>
    public static class BoxSelection
    {
        /// <summary>
        /// Boxes for a sales slot: free, same product, not empty.
        /// Order (S8): partly used / smallest boxes first, so no half-empty boxes are left lying around;
        /// on a tie, the box nearest to the player.
        /// </summary>
        public static BoxSearch ForSalesSlot(IEnumerable<IDeliveryBox> boxes, int product, Position3 player)
        {
            var search = new BoxSearch();
            List<IDeliveryBox> free = FreeBoxesOf(boxes, product, search);

            search.Usable = free
                .Where(box => box.ItemCount > 0)
                .OrderBy(box => box.ItemCount)
                .ThenBy(box => Position3.Distance(box.Position, player))
                .ToList();
            return search;
        }

        /// <summary>
        /// Boxes for a storage slot (W3, W5): free, same product, full, matching size.
        /// Whether the box is open or closed does not matter: the game closes an open box itself when storing it
        /// (DispenseItem, verified in v1.07, see docs/GAME-API.md). Up to v0.4.1 open boxes were wrongly skipped.
        /// If the slot already holds boxes (or boxes are flying into it), its size applies.
        /// If it is empty, the nearest box decides the size (the game does the same: CheckBoxType).
        /// Order: the box nearest to the slot first.
        /// </summary>
        public static BoxSearch ForWarehouseSlot(IEnumerable<IDeliveryBox> boxes, IShelfSlot slot)
        {
            var search = new BoxSearch();
            if (slot == null)
                return search;

            var full = new List<IDeliveryBox>();
            foreach (IDeliveryBox box in FreeBoxesOf(boxes, slot.Product, search))
            {
                if (box.ItemCount <= 0)
                    continue; // empty boxes never go into storage

                if (box.ItemCount < box.FullItemCount)
                {
                    search.PartlyUsed++;
                    continue;
                }

                full.Add(box);
            }

            if (full.Count == 0)
                return search;

            List<IDeliveryBox> nearestFirst = full
                .OrderBy(box => Position3.Distance(box.Position, slot.Position))
                .ToList();

            bool slotSizeIsFixed = slot.Count + slot.Reserved > 0;
            bool wantBig = slotSizeIsFixed ? slot.HoldsBigBoxes : nearestFirst[0].IsBig;

            search.Usable = nearestFirst.Where(box => box.IsBig == wantBig).ToList();
            search.OtherSize = nearestFirst.Count - search.Usable.Count;
            return search;
        }

        /// <summary>Free boxes with the product. Also counts the non-empty boxes that belong to workers.</summary>
        private static List<IDeliveryBox> FreeBoxesOf(IEnumerable<IDeliveryBox> boxes, int product, BoxSearch search)
        {
            var result = new List<IDeliveryBox>();
            if (boxes == null || product == ProductId.None)
                return result;

            foreach (IDeliveryBox box in boxes)
            {
                if (box == null || box.Product != product)
                    continue;

                if (box.Availability == BoxAvailability.ClaimedByWorker)
                {
                    if (box.ItemCount > 0)
                        search.ReservedByWorkers++;
                    continue;
                }

                if (box.Availability == BoxAvailability.Free)
                    result.Add(box);
            }

            return result;
        }
    }
}
