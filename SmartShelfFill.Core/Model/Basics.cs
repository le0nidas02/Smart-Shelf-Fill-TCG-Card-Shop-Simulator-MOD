namespace SmartShelfFill.Core
{
    /// <summary>
    /// Products are values of the game's EItemType enum. The logic only uses the number behind them,
    /// which also covers products from content mods (e.g. Pokemon, values like 200086). SPEC L4.
    /// </summary>
    public static class ProductId
    {
        /// <summary>EItemType.None: slot without a label.</summary>
        public const int None = -1;
    }

    /// <summary>Kind of slot the player is looking at (SPEC W2).</summary>
    public enum SlotKind
    {
        /// <summary>Sales shelf: the fill key puts items from boxes onto the shelf (feature 1).</summary>
        Sales,

        /// <summary>Storage shelf: the fill key stores full boxes (feature 2).</summary>
        Warehouse,

        /// <summary>Neither (e.g. a slot without a linked shelf).</summary>
        Other
    }

    /// <summary>What happens to boxes that become empty while filling (SPEC S10).</summary>
    public enum EmptyBoxMode
    {
        /// <summary>Big boxes into an empty box storage; otherwise, and all small boxes, into the trash bin.</summary>
        StorageThenTrash,

        /// <summary>Always into the trash bin.</summary>
        TrashOnly,

        /// <summary>Leave them where they are.</summary>
        Keep
    }

    /// <summary>
    /// Kind of feedback for the player (SPEC S11). Normally the mod shows its own precise text
    /// (<see cref="F6Outcome.PlayerMessage"/>). Only if that is not possible, the matching built-in game text appears.
    /// </summary>
    public enum Hint
    {
        None,
        SlotFull,
        NoLabel,
        NoMatchingBox,
        NotAShelf
    }

    /// <summary>
    /// Settings the logic needs (SPEC section 4, <see cref="SettingsCatalog"/>).
    /// Boxes from storage as a source (UseWarehouseBoxes) will be added with milestone M5.
    /// </summary>
    public sealed class FillSettings
    {
        public bool UseLooseBoxes { get; set; } = true;
        public EmptyBoxMode EmptyBoxMode { get; set; } = EmptyBoxMode.StorageThenTrash;
    }
}
