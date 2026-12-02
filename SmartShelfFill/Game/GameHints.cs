using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using SmartShelfFill.Core;
using SmartShelfFill.Logging;
using TMPro;
using UnityEngine;

namespace SmartShelfFill.Game
{
    /// <summary>
    /// Shows the hint of a run in the game's hint popup (the same line as "Shelf is full").
    ///
    ///  - Normal case: the mod's own precise text (<see cref="F6Outcome.PlayerMessage"/>, e.g. "No full box of X
    ///    found (1 used by a worker)"). It goes into a free line of the popup, exactly as
    ///    NotEnoughResourceTextPopup.ShowText does it (IL v1.07: set the text, activate the line; the line then fades
    ///    out by itself). Look and fade-out are therefore the same as the game's.
    ///  - Fallback (game changed, see GameApiRequirements.Optional, or an error): the matching built-in,
    ///    translated game text (<see cref="Hint"/>). It does not always fit exactly, but it is better than nothing.
    ///
    /// The same own text appears at most every 2 seconds (like the game), so repeated presses do not pile up.
    /// If the last hint of this mod is still visible, exactly that line is overwritten and restarted instead of opening a
    /// second line (in v0.5.0 "Restock all: filling..." and the result overlapped otherwise).
    /// </summary>
    internal sealed class GameHints
    {
        private const float RepeatSeconds = 2f;

        private readonly ModLog log;
        private bool ownTextsAvailable;
        private string lastText;
        private float lastShownAt = -1000f;

        /// <summary>Popup line that shows the last hint of this mod (-1 = none).</summary>
        private int ownLine = -1;

        internal GameHints(bool ownTextsAvailable, ModLog log)
        {
            this.ownTextsAvailable = ownTextsAvailable;
            this.log = log;
        }

        internal void Show(F6Outcome outcome)
        {
            if (outcome != null)
                Show(outcome.PlayerMessage, outcome.Hint);
        }

        /// <param name="message">Own text (English, one line); null/empty = game text only.</param>
        /// <param name="fallback">Built-in game text if the own text cannot be shown (<see cref="Hint.None"/> = none).</param>
        internal void Show(string message, Hint fallback)
        {
            if (ownTextsAvailable && !string.IsNullOrEmpty(message) && TryShowOwnText(message))
                return;

            ShowGameText(fallback);
        }

        private bool TryShowOwnText(string text)
        {
            float now = Time.unscaledTime;
            if (text == lastText && now - lastShownAt < RepeatSeconds)
                return true; // still visible

            try
            {
                if (!WriteIntoFreePopupLine(text))
                    return false;
            }
            catch (Exception ex)
            {
                // Report only once, then use the game texts permanently.
                ownTextsAvailable = false;
                log?.Warn($"Own hint texts switched off after an error while showing one: {ex.GetType().Name}: {ex.Message}");
                return false;
            }

            lastText = text;
            lastShownAt = now;
            return true;
        }

        /// <summary>
        /// Writes the text into the first free line of the popup and shows it.
        /// false = the popup does not exist right now (the caller then shows the game text).
        /// Separate method (NoInlining), so a field missing after a game update arrives here as an exception.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool WriteIntoFreePopupLine(string text)
        {
            if (!CSingleton<NotEnoughResourceTextPopup>.InstanceExist())
                return false;

            NotEnoughResourceTextPopup popup = CSingleton<NotEnoughResourceTextPopup>.Instance;
            if (popup == null)
                return false;

            List<GameObject> lines = popup.m_ShowTextGameObjectList;
            List<TextMeshProUGUI> labels = popup.m_ShowTextList;
            if (lines == null || labels == null)
                return false;

            // The last hint of this mod is still visible: overwrite the same line and restart it (off/on restarts the
            // line's fade-in and fade-out), so nothing overlaps.
            if (ownLine >= 0 && ownLine < lines.Count && ownLine < labels.Count)
            {
                GameObject own = lines[ownLine];
                TextMeshProUGUI ownLabel = labels[ownLine];
                if (own != null && ownLabel != null && own.activeSelf && ownLabel.text == lastText)
                {
                    ownLabel.text = text;
                    own.SetActive(false);
                    own.SetActive(true);
                    return true;
                }
            }

            ownLine = -1;
            for (int i = 0; i < lines.Count && i < labels.Count; i++)
            {
                GameObject line = lines[i];
                TextMeshProUGUI label = labels[i];
                if (line == null || label == null || line.activeSelf)
                    continue;

                label.text = text;
                line.SetActive(true);
                ownLine = i;
                return true;
            }

            return true; // all lines are busy: like the game, show nothing extra
        }

        /// <summary>Built-in texts translated by the game. Values of ENotEnoughResourceText: see docs/GAME-API.md.</summary>
        private static void ShowGameText(Hint hint)
        {
            switch (hint)
            {
                case Hint.SlotFull:
                    NotEnoughResourceTextPopup.ShowText(ENotEnoughResourceText.ShelfNoSlot);
                    break;
                case Hint.NoLabel:
                    NotEnoughResourceTextPopup.ShowText(ENotEnoughResourceText.ShelfWrongItemType);
                    break;
                case Hint.NoMatchingBox:
                    NotEnoughResourceTextPopup.ShowText(ENotEnoughResourceText.BoxNoItem);
                    break;
                case Hint.NotAShelf:
                    NotEnoughResourceTextPopup.ShowText(ENotEnoughResourceText.CanOnlyPutItemOnThisShelf);
                    break;
            }
        }
    }
}
