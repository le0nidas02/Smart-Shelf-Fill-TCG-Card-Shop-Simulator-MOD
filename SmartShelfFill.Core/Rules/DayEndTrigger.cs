namespace SmartShelfFill.Core
{
    /// <summary>
    /// Detects the moment the player ends the day (SPEC section 2e, D1-D6).
    ///
    /// In the game (IL v1.07), "End Day" (key or confirm button) calls InteractionPlayerController.ShowGoNextDayScreen,
    /// which calls EndOfDayReportScreen.OpenScreen. From then on EndOfDayReportScreen.IsActive() is true until the next
    /// day starts. The mod polls this value every frame (no Harmony patches) and reacts to the change from false to true.
    ///
    /// The first observation never triggers (for example when the mod is enabled while the report is open),
    /// so nothing starts unexpectedly.
    /// </summary>
    public sealed class DayEndTrigger
    {
        private bool? wasOpen;

        /// <summary>Call once per frame. Returns true exactly in the frame in which the day report opens.</summary>
        public bool Observe(bool reportOpen)
        {
            bool opened = wasOpen == false && reportOpen;
            wasOpen = reportOpen;
            return opened;
        }

        /// <summary>Forgets the last observation (for example when the mod is disabled). The next observation does not trigger.</summary>
        public void Reset()
        {
            wasOpen = null;
        }
    }
}
