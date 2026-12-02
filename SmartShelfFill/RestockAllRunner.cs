using System;
using System.Collections.Generic;
using System.Linq;
using SmartShelfFill.Core;
using SmartShelfFill.Game;
using SmartShelfFill.Logging;
using UnityEngine;

namespace SmartShelfFill
{
    /// <summary>
    /// "Restock all" (key, default F7; SPEC section 2d): fills all sales slots, then all storage slots.
    ///
    /// Sequence:
    ///   Key (or end of day, <see cref="OnDayEnd"/>) -> start: guard (<see cref="PlayerGuard"/>), collect all slots
    ///           (<see cref="GameWorld.CollectAllSlots"/>), decide the order (<see cref="RestockAllPlan"/>), hint "filling N slots...".
    ///   Every frame (<see cref="Tick"/>): collect boxes afresh, <see cref="RestockAllRun.Step"/> (at most one slot with work).
    ///   End: summary to the log and as a hint in the game.
    ///   Key pressed again / mod disabled / player gone (save changed) -> cancel.
    ///
    /// Errors: everything is wrapped in try/catch -> <see cref="ErrorReport"/>, the run ends. A crash during the run is
    /// reported by <see cref="RunMarker"/> on the next start. The run object (with the slots) is dropped at the end
    /// (CLAUDE.md rule 12).
    /// </summary>
    internal sealed class RestockAllRunner
    {
        private readonly ModLog log;
        private readonly RunMarker marker;
        private readonly Func<FillSettings> readSettings;
        private readonly string gameInfo;
        private readonly GameHints hints;
        private readonly Func<int, string> productDisplayName;
        private readonly ConfigManagerWindow configManagerWindow;
        private readonly bool available;
        private readonly RunJournal journal = new RunJournal();

        private RestockAllRun run;
        private int runId;
        private float startedAt;

        /// <param name="available">false = required game members are missing (game changed); the key only reports that.</param>
        internal RestockAllRunner(ModLog log, RunMarker marker, Func<FillSettings> readSettings, string gameInfo,
            GameHints hints, Func<int, string> productDisplayName, ConfigManagerWindow configManagerWindow, bool available)
        {
            this.log = log;
            this.marker = marker;
            this.readSettings = readSettings;
            this.gameInfo = gameInfo;
            this.hints = hints;
            this.productDisplayName = productDisplayName;
            this.configManagerWindow = configManagerWindow;
            this.available = available;
        }

        internal bool IsRunning => run != null;

        /// <summary>Key pressed: start, or cancel a running pass.</summary>
        internal void OnHotkey()
        {
            if (run != null)
            {
                Stop("key pressed again");
                return;
            }

            if (!available)
            {
                log.Warn("Restock all is not available: game members are missing (see the warning at start-up).");
                hints.Show(PlayerMessages.RestockAllUnavailable, Hint.None);
                return;
            }

            TryStart(atDayEnd: false);
        }

        /// <summary>
        /// The player ended the day and the setting "Restock At End Of Day" is on (SPEC 2e).
        /// If a pass is already running (F7), it simply continues.
        /// </summary>
        internal void OnDayEnd()
        {
            if (run != null)
            {
                log.Info("End of day: Restock all is already running, no second pass.");
                return;
            }

            if (!available)
            {
                log.Warn("End of day: Restock all is not available (game members are missing, see the warning at start-up).");
                return;
            }

            TryStart(atDayEnd: true);
        }

        /// <summary>Cancels a running pass (e.g. mod disabled in the settings). Without a pass: nothing.</summary>
        internal void Stop(string reason)
        {
            if (run == null)
                return;

            log.Info($"[Restock all #{runId}] Cancelled: {reason}.");
            run.Cancel();
            Finish();
        }

        /// <summary>Called once per frame from Plugin.Update. Without a running pass it returns at once.</summary>
        internal void Tick()
        {
            if (run == null)
                return;

            try
            {
                InteractionPlayerController player = GameWorld.FindPlayer(out _);
                if (player == null)
                {
                    Stop("player is gone (save changed or main menu?)");
                    return;
                }

                List<SlotResult> done = run.Step(GameWorld.CollectBoxes(player));
                foreach (SlotResult result in done)
                    LogSlot(result);

                if (run.IsFinished)
                    Finish();
            }
            catch (Exception ex)
            {
                Fail(ex);
            }
        }

        /// <param name="atDayEnd">true = automatic start at the end of the day: own guard (menus do not count, the day report
        /// is one), own hint, and no hint when everything is full.</param>
        private void TryStart(bool atDayEnd)
        {
            runId++;
            journal.Clear();

            try
            {
                InteractionPlayerController player = GameWorld.FindPlayer(out _);
                Func<string, bool> isModeActive = mode => GameWorld.IsModeActive(player, mode);
                string reason;
                bool allowed = atDayEnd
                    ? PlayerGuard.CanRestockAtDayEnd(player != null, isModeActive, out reason)
                    : PlayerGuard.CanAct(player != null, configManagerWindow.IsOpen(), isModeActive, out reason);
                if (!allowed)
                {
                    if (atDayEnd)
                        log.Info($"[Restock all #{runId}] End of day: skipped, {reason}.");
                    else
                        log.Debug($"[Restock all #{runId}] ignored: {reason}.");
                    return;
                }

                List<IShelfSlot> allSlots = GameWorld.CollectAllSlots();
                List<IShelfSlot> plan = RestockAllPlan.Order(allSlots, GameConvert.ToPosition(player.transform.position));
                int salesSlots = plan.Count(slot => slot.Kind == SlotKind.Sales);

                log.Info($"[Restock all #{runId}] Start{(atDayEnd ? " (end of day)" : "")}: {salesSlots} sales slot(s), then {plan.Count - salesSlots} " +
                         $"storage slot(s) with space (of {allSlots.Count} slots in total).");

                if (plan.Count == 0)
                {
                    if (!atDayEnd)
                        hints.Show(PlayerMessages.RestockAllNothingToDo, Hint.None);
                    return;
                }

                run = new RestockAllRun(plan, readSettings(), new GameEmptyBoxBin(), journal, GameConvert.ProductName, productDisplayName);
                startedAt = Time.realtimeSinceStartup;
                marker.Begin(runId, $"Restock all #{runId} ({plan.Count} slots)", DateTime.Now);
                hints.Show(atDayEnd ? PlayerMessages.RestockAtDayEndStarting(plan.Count) : PlayerMessages.RestockAllStarting(plan.Count),
                    Hint.None);
            }
            catch (Exception ex)
            {
                Fail(ex);
            }
        }

        private void Finish()
        {
            RestockAllOutcome outcome = run.Outcome;
            float seconds = Time.realtimeSinceStartup - startedAt;
            string line = $"[Restock all #{runId}] {outcome.Summary} Duration: {seconds:0.0} s.";

            if (outcome.AbortedSlots > 0)
            {
                log.Warn(line);
                log.Warn($"[Restock all #{runId}] Last steps:{Environment.NewLine}   " +
                         string.Join(Environment.NewLine + "   ", journal.Snapshot()));
            }
            else
            {
                log.Info(line);
            }

            hints.Show(outcome.PlayerMessage, Hint.None);
            run = null;
            marker.End();
        }

        private void Fail(Exception ex)
        {
            log.Error(ErrorReport.Build(ex, new ErrorContext
            {
                ModVersion = Plugin.PluginVersion,
                GameInfo = gameInfo,
                RunId = runId,
                Action = $"Restock all #{runId}",
                RecentSteps = journal.Snapshot(),
                Time = DateTime.Now
            }));

            hints.Show(PlayerMessages.Stopped, Hint.None);
            if (run != null)
            {
                run = null;
                marker.End();
            }
        }

        /// <summary>Slots with work as info, safety stops as warnings, everything else only in the debug log.</summary>
        private void LogSlot(SlotResult result)
        {
            F6Outcome outcome = result.Outcome;
            string line = $"[Restock all #{runId}]   {outcome.Summary}";

            if (outcome.Aborted)
                log.Warn(line);
            else if (outcome.ItemsMoved > 0 || outcome.BoxesStored > 0)
                log.Info(line);
            else
                log.Debug(line);
        }
    }
}
