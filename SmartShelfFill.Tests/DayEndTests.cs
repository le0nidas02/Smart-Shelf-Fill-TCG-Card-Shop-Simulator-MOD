using System.Linq;
using SmartShelfFill.Core;
using Xunit;

namespace SmartShelfFill.Tests
{
    /// <summary>Restock all at the end of the day (SPEC section 2e, test cases DT1-DT7).</summary>
    public class DayEndTests
    {
        [Fact]
        public void DT1_ReportOpens_TriggersOnce()
        {
            var trigger = new DayEndTrigger();
            Assert.False(trigger.Observe(false));
            Assert.True(trigger.Observe(true));
            Assert.False(trigger.Observe(true)); // report stays open: not again
            Assert.False(trigger.Observe(true));
        }

        [Fact]
        public void DT2_NextDay_TriggersAgain()
        {
            var trigger = new DayEndTrigger();
            trigger.Observe(false);
            Assert.True(trigger.Observe(true));
            Assert.False(trigger.Observe(false)); // neuer Tag
            Assert.True(trigger.Observe(true));   // next end of day
        }

        [Fact]
        public void DT3_FirstObservation_NeverTriggers()
        {
            // Mod enabled or loaded while the day report is open: start nothing.
            var trigger = new DayEndTrigger();
            Assert.False(trigger.Observe(true));
            Assert.False(trigger.Observe(true));
        }

        [Fact]
        public void DT4_AfterReset_FirstObservationDoesNotTrigger()
        {
            var trigger = new DayEndTrigger();
            trigger.Observe(false);
            trigger.Reset(); // Mod ausgeschaltet
            Assert.False(trigger.Observe(true)); // enabled again while the report is open
            Assert.False(trigger.Observe(false));
            Assert.True(trigger.Observe(true));
        }

        [Fact]
        public void DT5_BoxInHandOrMenu_DoesNotBlock()
        {
            // The day report is a menu itself, and the mod never uses the box in the player's hands anyway.
            Assert.True(PlayerGuard.CanRestockAtDayEnd(true, mode => mode == "m_IsHoldBoxMode" || mode == "m_IsInUIMode", out string reason));
            Assert.Null(reason);
        }

        [Fact]
        public void DT6_MovingShelfOrBox_Blocks()
        {
            foreach (string field in PlayerGuard.MovingModeFields)
            {
                Assert.False(PlayerGuard.CanRestockAtDayEnd(true, mode => mode == field, out string reason));
                Assert.Contains(PlayerGuard.ReadableName(field), reason);
                Assert.Contains(field, PlayerGuard.BusyModeFields); // the fill key waits there too
            }
        }

        [Fact]
        public void DT7_NoPlayer_Blocks()
        {
            Assert.False(PlayerGuard.CanRestockAtDayEnd(false, _ => false, out string reason));
            Assert.Contains("player", reason);
        }

        [Fact]
        public void StartingMessage_FitsOneLine()
        {
            Assert.Equal("End of day: restocking 1 slot...", PlayerMessages.RestockAtDayEndStarting(1));
            Assert.True(PlayerMessages.RestockAtDayEndStarting(999).Length <= PlayerMessages.LineLength);
            Assert.True(SettingsCatalog.RestockAtEndOfDay.Description.Length <= SettingsCatalog.MaxDescriptionLength);
            Assert.False(SettingsCatalog.All.Single(s => s.Key == "RestockAtEndOfDay").Advanced);
        }
    }
}
