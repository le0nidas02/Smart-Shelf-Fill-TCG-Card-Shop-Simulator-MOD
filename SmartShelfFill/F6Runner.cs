using System;
using System.Collections.Generic;
using SmartShelfFill.Core;
using SmartShelfFill.Game;
using SmartShelfFill.Logging;

namespace SmartShelfFill
{
    /// <summary>
    /// Connects key press, game and logic. One press of the fill key (default F6) runs like this:
    ///   1. May the player act right now? (<see cref="PlayerGuard"/>; F1 menu open -> no)
    ///   2. Which slot is the player looking at? (<see cref="GameWorld.FindTargetCompartment"/>)
    ///   3. Run the logic (<see cref="ShelfAction"/>) with game adapters (<see cref="GameSlot"/>, <see cref="GameBox"/>)
    ///   4. Log the result and show a hint in the game (<see cref="GameHints"/>)
    ///
    /// Errors: every error is caught and logged as a readable error report (<see cref="ErrorReport"/>).
    /// The game keeps running. If the game itself crashes during a run, the run marker
    /// (<see cref="RunMarker"/>) reports it on the next start.
    /// </summary>
    internal sealed class F6Runner
    {
        private readonly ModLog log;
        private readonly RunMarker marker;
        private readonly Func<FillSettings> readSettings;
        private readonly string gameInfo;
        private readonly RunJournal journal = new RunJournal();
        private readonly GameHints hints;
        private readonly Func<int, string> productDisplayName;
        private readonly ConfigManagerWindow configManagerWindow;
        private int runId;

        /// <param name="hints">Hints in the game (shared with "Restock all", so texts do not pile up).</param>
        /// <param name="productDisplayName">Product name for player messages.</param>
        /// <param name="configManagerWindow">Is the F1 menu open?</param>
        internal F6Runner(ModLog log, RunMarker marker, Func<FillSettings> readSettings, string gameInfo,
            GameHints hints, Func<int, string> productDisplayName, ConfigManagerWindow configManagerWindow)
        {
            this.log = log;
            this.marker = marker;
            this.readSettings = readSettings;
            this.gameInfo = gameInfo;
            this.hints = hints;
            this.productDisplayName = productDisplayName;
            this.configManagerWindow = configManagerWindow;
        }

        internal void OnHotkey()
        {
            runId++;
            journal.Clear();
            string action = $"Fill run #{runId}";
            bool markerWritten = false;

            try
            {
                InteractionPlayerController player = GameWorld.FindPlayer(out string playerSource);
                bool settingsMenuOpen = configManagerWindow.IsOpen();
                if (!PlayerGuard.CanAct(player != null, settingsMenuOpen, mode => GameWorld.IsModeActive(player, mode), out string reason))
                {
                    log.Debug($"[Fill #{runId}] ignored: {reason}.");
                    return;
                }

                ShelfCompartment compartment = GameWorld.FindTargetCompartment(player, out string source);
                if (compartment == null)
                {
                    log.Info($"[Fill #{runId}] No shelf slot targeted.");
                    return;
                }

                log.Debug($"[Fill #{runId}] Player found via: {playerSource}");
                var slot = new GameSlot(compartment);
                string productName = GameConvert.ProductName(slot.Product);
                action = $"Fill on {slot.Description} ({productName})";
                journal.Add($"Target ({source}): {slot.Description}, product {productName}, " +
                            $"occupancy {slot.Count}/{slot.Capacity}, reserved {slot.Reserved}");

                marker.Begin(runId, action, DateTime.Now);
                markerWritten = true;

                List<IDeliveryBox> boxes = GameWorld.CollectBoxes(player);
                journal.Add($"{boxes.Count} delivery boxes in the game");

                var shelfAction = new ShelfAction(new GameEmptyBoxBin(), journal, GameConvert.ProductName, productDisplayName);
                F6Outcome outcome = shelfAction.Run(slot, boxes, GameConvert.ToPosition(player.transform.position), readSettings());

                Report(outcome);
            }
            catch (Exception ex)
            {
                log.Error(ErrorReport.Build(ex, new ErrorContext
                {
                    ModVersion = Plugin.PluginVersion,
                    GameInfo = gameInfo,
                    RunId = runId,
                    Action = action,
                    RecentSteps = journal.Snapshot(),
                    Time = DateTime.Now
                }));
            }
            finally
            {
                if (markerWritten)
                    marker.End();
            }
        }

        private void Report(F6Outcome outcome)
        {
            string line = $"[Fill #{runId}] {outcome.Summary}";

            if (outcome.Aborted)
            {
                // Safety stop (SPEC L1): always log the last steps, so the reason can be traced.
                log.Warn(line);
                log.Warn($"[Fill #{runId}] Last steps:{Environment.NewLine}   " +
                         string.Join(Environment.NewLine + "   ", journal.Snapshot()));
            }
            else
            {
                log.Info(line);
                if (log.DebugEnabled)
                {
                    foreach (string step in journal.Snapshot())
                        log.Debug($"[Fill #{runId}]    {step}");
                }
            }

            if (!string.IsNullOrEmpty(outcome.PlayerMessage))
                log.Debug($"[Fill #{runId}] Hint in the game: {outcome.PlayerMessage}");

            hints.Show(outcome);
        }
    }
}
