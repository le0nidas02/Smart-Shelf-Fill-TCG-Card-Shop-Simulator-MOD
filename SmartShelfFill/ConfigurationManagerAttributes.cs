namespace SmartShelfFill
{
    /// <summary>
    /// Extra information for the F1 menu (BepInEx Configuration Manager), attached as a "tag" to every setting
    /// (<see cref="Plugin"/>.Bind). The Configuration Manager recognises the class by its NAME and copies every public,
    /// non-null field to its property of the same name (verified in v19.1, SettingEntryBase.SetFromAttributes).
    /// Therefore do not rename the class or its fields. Only the fields this mod uses are declared.
    ///
    /// The "Mod Config" app of the ShopOS tablet reads none of this except a bool field "Browsable" (not needed here);
    /// it takes section, key and description directly from the config.
    /// </summary>
    internal sealed class ConfigurationManagerAttributes
    {
        /// <summary>Order within the section: higher = further up.</summary>
        public int? Order;

        /// <summary>Display name instead of the key.</summary>
        public string DispName;

        /// <summary>true = only visible when "Advanced settings" is ticked in the F1 menu.</summary>
        public bool? IsAdvanced;
    }
}
