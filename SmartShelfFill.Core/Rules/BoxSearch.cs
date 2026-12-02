using System.Collections.Generic;

namespace SmartShelfFill.Core
{
    /// <summary>
    /// Result of the box search for one slot (<see cref="BoxSelection"/>): the boxes that will be used and, for clear
    /// player messages, why other boxes with the same product were not eligible.
    /// Example message: "No full box of X found (2 not full, 1 used by a worker)."
    /// Plain result container; setters are public so tests can check messages directly.
    /// </summary>
    public sealed class BoxSearch
    {
        /// <summary>Boxes that will be used, in exactly this order.</summary>
        public List<IDeliveryBox> Usable { get; set; } = new List<IDeliveryBox>();

        /// <summary>Non-empty boxes with the product that a worker is using or walking to (SPEC S14, W8).</summary>
        public int ReservedByWorkers { get; set; }

        /// <summary>Storage slots only: loose boxes with the product that are not full (only full boxes are stored, W3).</summary>
        public int PartlyUsed { get; set; }

        /// <summary>Storage slots only: full boxes with the product but of the other size than the slot (W5).</summary>
        public int OtherSize { get; set; }
    }
}
