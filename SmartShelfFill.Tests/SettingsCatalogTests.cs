using System;
using System.Linq;
using SmartShelfFill.Core;
using Xunit;

namespace SmartShelfFill.Tests
{
    /// <summary>
    /// Settings page in the F1 menu and in the ShopOS tablet (Mod Config). The rules come from the behaviour of both menus
    /// (verified in the IL: Configuration Manager v19.1, ShopOS 1.2.4), see docs/GAME-API.md.
    /// </summary>
    public class SettingsCatalogTests
    {
        [Fact]
        public void Descriptions_FitIntoTheTablet_WithoutBeingCut()
        {
            foreach (SettingInfo setting in SettingsCatalog.All)
            {
                Assert.False(string.IsNullOrWhiteSpace(setting.Description), setting.Key);
                Assert.True(setting.Description.Length <= SettingsCatalog.MaxDescriptionLength,
                    $"{setting.Key}: {setting.Description.Length} characters, the tablet cuts at {SettingsCatalog.MaxDescriptionLength}");
                Assert.DoesNotContain("\n", setting.Description);
            }
        }

        [Fact]
        public void BothMenus_ShowGeneralFirst_BecauseTheySortSectionsAlphabetically()
        {
            string[] sectionsInMenuOrder = SettingsCatalog.All
                .Select(setting => setting.Section)
                .Distinct()
                .OrderBy(section => section, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            Assert.Equal(new[] { SettingsCatalog.GeneralSection, SettingsCatalog.SourcesSection, SettingsCatalog.TroubleshootingSection },
                sectionsInMenuOrder);
        }

        [Fact]
        public void TabletOrder_AndF1Order_AreTheSame()
        {
            // Tablet: binding order (= All). F1 menu: Order descending.
            foreach (IGrouping<string, SettingInfo> section in SettingsCatalog.All.GroupBy(setting => setting.Section))
            {
                SettingInfo[] bound = section.ToArray();
                SettingInfo[] f1 = section.OrderByDescending(setting => setting.Order).ToArray();
                Assert.Equal(bound.Select(s => s.Key), f1.Select(s => s.Key));
                Assert.Equal(bound.Length, bound.Select(s => s.Order).Distinct().Count());
            }
        }

        [Fact]
        public void KeysAreUnique_AndNamesReadable()
        {
            Assert.Equal(SettingsCatalog.All.Count, SettingsCatalog.All.Select(s => s.Section + "/" + s.Key).Distinct().Count());

            Assert.Equal("Fill Key", SettingsCatalog.FillKey.DisplayName);
            Assert.Equal("Restock All Key", SettingsCatalog.RestockAllKey.DisplayName);
            Assert.Equal("Empty Box Handling", SettingsCatalog.EmptyBoxHandling.DisplayName);
            Assert.Equal("Use Loose Boxes", SettingsCatalog.UseLooseBoxes.DisplayName);
            Assert.Equal("Debug Logging", SettingsCatalog.DebugLogging.DisplayName);
            Assert.Equal("Enabled", SettingsCatalog.Enabled.DisplayName);
            Assert.Equal("Restock At End Of Day", SettingsCatalog.RestockAtEndOfDay.DisplayName);
        }

        [Fact]
        public void ConfigFileIdentity_StaysTheSame()
        {
            // Section/key are the identity in the .cfg. Existing user values must keep working (SPEC R3).
            Assert.Equal("General", SettingsCatalog.FillKey.Section);
            Assert.Equal("FillKey", SettingsCatalog.FillKey.Key);
            Assert.Equal("General", SettingsCatalog.EmptyBoxHandling.Section);
            Assert.Equal("EmptyBoxHandling", SettingsCatalog.EmptyBoxHandling.Key);
            Assert.Equal("Sources", SettingsCatalog.UseLooseBoxes.Section);
            Assert.Equal("UseLooseBoxes", SettingsCatalog.UseLooseBoxes.Key);
            Assert.Equal("General", SettingsCatalog.RestockAllKey.Section);
            Assert.Equal("RestockAllKey", SettingsCatalog.RestockAllKey.Key);
            Assert.Equal("General", SettingsCatalog.RestockAtEndOfDay.Section);
            Assert.Equal("RestockAtEndOfDay", SettingsCatalog.RestockAtEndOfDay.Key);
        }

        [Fact]
        public void GeneralSection_ShowsTheKeysRightAfterTheMainSwitch()
        {
            string[] general = SettingsCatalog.All
                .Where(setting => setting.Section == SettingsCatalog.GeneralSection)
                .Select(setting => setting.Key)
                .ToArray();

            Assert.Equal(new[] { "Enabled", "FillKey", "RestockAllKey", "RestockAtEndOfDay", "EmptyBoxHandling" }, general);
        }

        [Fact]
        public void OnlyDebugLogging_IsAdvanced()
        {
            Assert.True(SettingsCatalog.DebugLogging.Advanced);
            Assert.Equal(1, SettingsCatalog.All.Count(setting => setting.Advanced));
        }

        [Fact]
        public void MessageAboutTurnedOffBoxes_NamesTheRealSetting()
        {
            Assert.Contains(SettingsCatalog.UseLooseBoxes.DisplayName, PlayerMessages.LooseBoxesTurnedOff);
        }
    }
}
