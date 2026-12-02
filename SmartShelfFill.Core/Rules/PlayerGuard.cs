using System;
using System.Collections.Generic;

namespace SmartShelfFill.Core
{
    /// <summary>
    /// May the mod act right now? (SPEC S12) Only in normal walking mode with empty hands.
    ///
    /// The checks use the player's mode flags (fields of InteractionPlayerController), the same flags
    /// the game evaluates in InteractionPlayerController.Update.
    /// Deliberately NOT the mouse cursor: it is visible after Alt-Tab although no menu is open (bug in v0.3.0).
    /// </summary>
    public static class PlayerGuard
    {
        /// <summary>Field names in the game; if any of them is true, the fill key does nothing.</summary>
        public static readonly IReadOnlyList<string> BusyModeFields = new[]
        {
            // Menus and screens
            "m_IsInUIMode",
            "m_IsPhoneScreenMode",
            "m_IsDecoScreenMode",
            "m_IsCashCounterMode",
            "m_IsWorkerInteractMode",
            "m_IsViewCardAlbumMode",
            "m_IsExitingViewCardAlbumMode",
            "m_IsCameraTakePhotoMode",
            "m_IsSelectingCardForGradingScreen",
            "m_IsSelectingCardForEditDeckScreen",
            "m_IsSelectingCardForBulkDonationBoxScreen",
            "m_IsPlayTableGameMode",
            "m_IsPlayingTopDownGameMode",

            // Something in the hands, or an object is being moved
            "m_IsHoldBoxMode",
            "m_IsHoldItemMode",
            "m_IsHoldCardMode",
            "m_IsHoldSprayMode",
            "m_IsMovingObjectMode",
            "m_IsMovingObjectVerticalMode",
            "m_IsMovingBoxMode",
            "m_IsScanRestockMode",
            "m_IsOpeningCardBox"
        };

        /// <summary>
        /// Flags that also hold back the automatic restock at the end of the day: the player is moving a shelf or a box.
        /// Menus do not count there (the day report IS a menu), and a box in the player's hands is never used anyway
        /// (GameWorld.ClaimedBoxes).
        /// </summary>
        public static readonly IReadOnlyList<string> MovingModeFields = new[]
        {
            "m_IsMovingObjectMode",
            "m_IsMovingObjectVerticalMode",
            "m_IsMovingBoxMode"
        };

        /// <summary>May "Restock all" start automatically at the end of the day? (SPEC D3)</summary>
        public static bool CanRestockAtDayEnd(bool playerFound, Func<string, bool> isModeActive, out string reason)
        {
            if (!playerFound)
            {
                reason = "no player found (save not loaded yet?)";
                return false;
            }

            foreach (string modeField in MovingModeFields)
            {
                if (isModeActive != null && isModeActive(modeField))
                {
                    reason = $"the player is moving something ({ReadableName(modeField)})";
                    return false;
                }
            }

            reason = null;
            return true;
        }

        /// <param name="playerFound">Is there a player right now (save loaded)?</param>
        /// <param name="isModeActive">Reads one mode flag of the player (field name -> value).</param>
        /// <param name="reason">Readable reason if the mod may not act.</param>
        public static bool CanAct(bool playerFound, Func<string, bool> isModeActive, out string reason)
            => CanAct(playerFound, false, isModeActive, out reason);

        /// <param name="playerFound">Is there a player right now (save loaded)?</param>
        /// <param name="settingsMenuOpen">
        /// Is the F1 menu (BepInEx Configuration Manager) open? The key may be being rebound there.
        /// (The ShopOS tablet sets the game's phone mode itself, which <see cref="BusyModeFields"/> already covers.)
        /// </param>
        /// <param name="isModeActive">Reads one mode flag of the player (field name -> value).</param>
        /// <param name="reason">Readable reason if the mod may not act.</param>
        public static bool CanAct(bool playerFound, bool settingsMenuOpen, Func<string, bool> isModeActive, out string reason)
        {
            if (!playerFound)
            {
                reason = "no player found (save not loaded yet?)";
                return false;
            }

            if (settingsMenuOpen)
            {
                reason = "the settings menu (F1) is open";
                return false;
            }

            foreach (string modeField in BusyModeFields)
            {
                if (isModeActive != null && isModeActive(modeField))
                {
                    reason = $"the player is busy ({ReadableName(modeField)})";
                    return false;
                }
            }

            reason = null;
            return true;
        }

        /// <summary>"m_IsHoldBoxMode" -> "HoldBoxMode".</summary>
        public static string ReadableName(string modeField)
        {
            return modeField != null && modeField.StartsWith("m_Is") ? modeField.Substring(4) : modeField;
        }
    }
}
