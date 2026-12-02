using System.Collections.Generic;

namespace SmartShelfFill.Core
{
    /// <summary>
    /// One setting of the mod: where it is stored in the config file and how it appears in the menus.
    /// Section and key are its identity in the .cfg file: NEVER rename them after a release,
    /// or users lose their setting (SPEC R3).
    /// </summary>
    public sealed class SettingInfo
    {
        public SettingInfo(string section, string key, string description, int order, bool advanced = false)
        {
            Section = section;
            Key = key;
            Description = description;
            Order = order;
            Advanced = advanced;
        }

        public string Section { get; }

        public string Key { get; }

        /// <summary>
        /// Name in the F1 menu. The ShopOS tablet splits the key into words itself ("FillKey" -> "Fill Key");
        /// the same rule is used here so both menus show the same names.
        /// </summary>
        public string DisplayName => Words.FromIdentifier(Key);

        /// <summary>English, at most <see cref="SettingsCatalog.MaxDescriptionLength"/> characters.</summary>
        public string Description { get; }

        /// <summary>Order in the F1 menu within the section: higher = further up.</summary>
        public int Order { get; }

        /// <summary>true = only visible in the F1 menu when "Advanced settings" is ticked there.</summary>
        public bool Advanced { get; }
    }

    /// <summary>
    /// All settings in one place (SPEC section 4). They appear
    ///  - in <c>BepInEx\config\leonp.tcgshop.smartshelffill.cfg</c>,
    ///  - in the F1 menu (BepInEx Configuration Manager),
    ///  - in the "Mod Config" app of the ShopOS tablet (which lists every mod with settings by itself).
    ///
    /// Both menus sort sections alphabetically, hence General, Sources, Troubleshooting.
    /// Within a section the tablet shows the binding order (= <see cref="All"/>) and the F1 menu sorts by
    /// <see cref="SettingInfo.Order"/>; both are kept identical.
    /// The tablet shows at most 150 characters of description (verified in ShopOS 1.2.4, Page.MakeMod).
    /// </summary>
    public static class SettingsCatalog
    {
        public const string GeneralSection = "General";
        public const string SourcesSection = "Sources";
        public const string TroubleshootingSection = "Troubleshooting";

        /// <summary>The ShopOS tablet cuts longer descriptions with "...".</summary>
        public const int MaxDescriptionLength = 150;

        public static readonly SettingInfo Enabled = new SettingInfo(GeneralSection, "Enabled",
            "Turns the mod on or off. When off, its keys do nothing.",
            order: 40);

        public static readonly SettingInfo FillKey = new SettingInfo(GeneralSection, "FillKey",
            "With empty hands, look at a shelf slot and press this key: sales slots get filled from boxes, storage slots get full boxes.",
            order: 30);

        public static readonly SettingInfo RestockAllKey = new SettingInfo(GeneralSection, "RestockAllKey",
            "Fills all sales slots first, then all storage slots, from boxes lying around. Takes a few seconds; press again to stop.",
            order: 20);

        public static readonly SettingInfo RestockAtEndOfDay = new SettingInfo(GeneralSection, "RestockAtEndOfDay",
            "When you end the day, Restock all runs by itself: sales slots first, then storage slots, from boxes lying around.",
            order: 15);

        public static readonly SettingInfo EmptyBoxHandling = new SettingInfo(GeneralSection, "EmptyBoxHandling",
            "Boxes that become empty: Storage Then Trash = big ones into an empty box storage, the rest into the trash. Keep = leave them.",
            order: 10);

        public static readonly SettingInfo UseLooseBoxes = new SettingInfo(SourcesSection, "UseLooseBoxes",
            "Fill sales slots from delivery boxes lying around (floor, delivery spot, outside). When off, sales slots are not filled.",
            order: 10);

        public static readonly SettingInfo DebugLogging = new SettingInfo(TroubleshootingSection, "DebugLogging",
            "Writes every step to BepInEx/SmartShelfFill/SmartShelfFill.log. Turn it on when you report a problem.",
            order: 10, advanced: true);

        /// <summary>All settings in binding order (= order in the tablet).</summary>
        public static IReadOnlyList<SettingInfo> All { get; } =
            new[] { Enabled, FillKey, RestockAllKey, RestockAtEndOfDay, EmptyBoxHandling, UseLooseBoxes, DebugLogging };
    }
}
