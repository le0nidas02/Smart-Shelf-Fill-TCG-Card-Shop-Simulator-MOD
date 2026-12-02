using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using SmartShelfFill.Core;
using SmartShelfFill.Game;
using SmartShelfFill.Logging;
using UnityEngine;

namespace SmartShelfFill
{
    /// <summary>
    /// BepInEx entry point.
    ///
    /// At start-up (Awake):
    ///   1. Bind the settings (<see cref="SettingsCatalog"/>). They appear by themselves in the F1 menu
    ///      (Configuration Manager) and in the "Mod Config" app of the ShopOS tablet.
    ///   2. Open the mod's own log file: BepInEx\SmartShelfFill\SmartShelfFill.log
    ///   3. Check whether a run was interrupted by a crash during the last session
    ///   4. Check the game version
    ///   5. Self-test: do all game members still exist? If not, the mod switches itself off with a clear message.
    ///      If only members for optional features are missing (own hint texts, Restock all), only that feature is off.
    ///
    /// Every frame (Update): check the keys (F6 = one slot, F7 = Restock all), advance a running Restock all by one
    /// step and watch for the end of the day. Without a key press and without a running pass: no search, no allocation.
    /// Settings are read afresh on every key press, so changes in the menus apply at once.
    /// Specification: docs/SPEC.md, architecture: docs/ARCHITECTURE.md
    /// </summary>
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "leonp.tcgshop.smartshelffill";
        public const string PluginName = "Smart Shelf Fill";
        public const string PluginVersion = "1.1.0";

        // Game build the mod was tested against (docs/GAME-API.md)
        private const string TestedGameVersion = "1.07";
        private const string TestedAssemblyHash = "bc83eec70f3feea51a2271f3eced3589ea09a4d41061e7ff8702dee3b3a9b227";

        private ConfigEntry<bool> modEnabled; // not "enabled": that is already a property of MonoBehaviour
        private ConfigEntry<KeyboardShortcut> fillKey;
        private ConfigEntry<KeyboardShortcut> restockAllKey;
        private ConfigEntry<bool> restockAtEndOfDay;
        private ConfigEntry<EmptyBoxMode> emptyBoxHandling;
        private ConfigEntry<bool> useLooseBoxes;
        private ConfigEntry<bool> debugLogging;

        private ModLog log;
        private F6Runner runner;
        private RestockAllRunner restockAll;
        private bool disabled;

        // Restock all at the end of the day (SPEC 2e): watches every frame whether the day report opens.
        private readonly DayEndTrigger dayEnd = new DayEndTrigger();
        private bool dayEndAvailable;

        private void Awake()
        {
            BindConfig();

            string modFolder = Path.Combine(Paths.BepInExRootPath, "SmartShelfFill");
            log = new ModLog(Logger, Path.Combine(modFolder, "SmartShelfFill.log"), () => debugLogging.Value);
            log.Info($"===== {PluginName} v{PluginVersion} starting =====");

            var marker = new RunMarker(new FileMarkerStore(Path.Combine(modFolder, "run-in-progress.txt")));
            string crashNote = marker.CheckPreviousSession();
            if (crashNote != null)
                log.Warn(crashNote);

            string gameInfo = CheckGameVersion();
            disabled = !RunSelfTest();
            bool ownHints = CheckOptionalGameParts("Own hint texts", "the built-in game texts", GameApiRequirements.Optional());
            bool restockAllAvailable = CheckOptionalGameParts("Restock all", "only the fill key", GameApiRequirements.ForRestockAll());
            dayEndAvailable = restockAllAvailable
                              && CheckOptionalGameParts("Restock at end of day", "only the key", GameApiRequirements.ForDayEnd());

            // Shared by the fill key and Restock all: one hint popup (no duplicate texts) and one view of the F1 menu.
            var hints = new GameHints(ownHints, log);
            var settingsMenu = new ConfigManagerWindow();
            Func<int, string> productDisplayName = ownHints
                ? (Func<int, string>)GameConvert.ProductDisplayName
                : GameConvert.ReadableProductName;

            runner = new F6Runner(log, marker, ReadSettings, gameInfo, hints, productDisplayName, settingsMenu);
            restockAll = new RestockAllRunner(log, marker, ReadSettings, gameInfo, hints, productDisplayName, settingsMenu,
                restockAllAvailable);
            Config.SettingChanged += OnSettingChanged;

            log.Info(disabled
                ? "Mod is DISABLED (reason: self-test, see above). The keys do nothing."
                : $"Ready. Keys: {fillKey.Value} (one slot), {restockAllKey.Value} (Restock all). " +
                  $"Restock all at end of day: {(restockAtEndOfDay.Value ? "on" : "off")}. " +
                  $"Mod {(modEnabled.Value ? "on" : "OFF (setting Enabled)")}. Own log: {log.FilePath}");
        }

        private void Update()
        {
            if (disabled)
                return;

            if (!modEnabled.Value)
            {
                restockAll.Stop("mod disabled in the settings"); // only if one is running
                dayEnd.Reset();
                return;
            }

            restockAll.Tick(); // one step per frame while Restock all runs; otherwise returns at once
            CheckDayEnd();

            if (restockAllKey.Value.IsDown())
            {
                restockAll.OnHotkey(); // starts, or cancels a running pass
                return;
            }

            if (fillKey.Value.IsDown())
            {
                if (restockAll.IsRunning)
                    log.Debug("Fill key ignored: Restock all is running.");
                else
                    runner.OnHotkey(); // catches all errors itself
            }
        }

        /// <summary>
        /// Day ended? Then (if the setting is on) run Restock all automatically. Observation always happens, even with the
        /// setting off, so switching it on during the day report triggers nothing. Costs two queries per frame.
        /// </summary>
        private void CheckDayEnd()
        {
            if (!dayEndAvailable)
                return;

            bool reportOpen;
            try
            {
                reportOpen = GameWorld.IsEndOfDayReportOpen();
            }
            catch (Exception ex)
            {
                dayEndAvailable = false; // report once, then off
                log.Warn($"Restock all at end of day switched off after an error while checking the day report: {ex.GetType().Name}: {ex.Message}");
                return;
            }

            if (dayEnd.Observe(reportOpen) && restockAtEndOfDay.Value)
            {
                log.Info("Day ended (day report open): Restock all starts automatically.");
                restockAll.OnDayEnd(); // catches all errors itself
            }
        }

        /// <summary>
        /// Binding order = order in the ShopOS tablet. Section, key and texts: <see cref="SettingsCatalog"/>.
        /// </summary>
        private void BindConfig()
        {
            modEnabled = Bind(SettingsCatalog.Enabled, true);
            fillKey = Bind(SettingsCatalog.FillKey, new KeyboardShortcut(KeyCode.F6));
            restockAllKey = Bind(SettingsCatalog.RestockAllKey, new KeyboardShortcut(KeyCode.F7));
            restockAtEndOfDay = Bind(SettingsCatalog.RestockAtEndOfDay, false); // SPEC D1: off until the player turns it on
            emptyBoxHandling = Bind(SettingsCatalog.EmptyBoxHandling, EmptyBoxMode.StorageThenTrash);
            useLooseBoxes = Bind(SettingsCatalog.UseLooseBoxes, true);
            debugLogging = Bind(SettingsCatalog.DebugLogging, false); // SPEC R8: off in releases
        }

        /// <summary>Binds a setting with display name, order and "Advanced" flag for the F1 menu.</summary>
        private ConfigEntry<T> Bind<T>(SettingInfo setting, T defaultValue)
        {
            var menuInfo = new ConfigurationManagerAttributes
            {
                Order = setting.Order,
                DispName = setting.DisplayName,
                IsAdvanced = setting.Advanced ? true : (bool?)null
            };

            return Config.Bind(setting.Section, setting.Key, defaultValue,
                new ConfigDescription(setting.Description, null, menuInfo));
        }

        private FillSettings ReadSettings()
        {
            return new FillSettings
            {
                UseLooseBoxes = useLooseBoxes.Value,
                EmptyBoxMode = emptyBoxHandling.Value
            };
        }

        /// <summary>Every change in the F1 menu, the tablet or the file is logged (helps with bug reports).</summary>
        private void OnSettingChanged(object sender, SettingChangedEventArgs args)
        {
            ConfigEntryBase setting = args?.ChangedSetting;
            if (setting?.Definition == null)
                return;

            log.Info($"Setting changed: {setting.Definition.Section}/{setting.Definition.Key} = {setting.BoxedValue}");
        }

        /// <summary>Compares the game with the tested build. Returns a short description for error reports.</summary>
        private string CheckGameVersion()
        {
            try
            {
                string version = Application.version;
                // Do not use Assembly.Location: Enhanced Prefab Loader patches Assembly-CSharp while loading (Location is then empty).
                byte[] dll = File.ReadAllBytes(Path.Combine(Paths.ManagedPath, "Assembly-CSharp.dll"));
                string hash = GameVersionCheck.Sha256Hex(dll);

                VersionMatch match = GameVersionCheck.Compare(TestedGameVersion, TestedAssemblyHash, version, hash);
                string text = GameVersionCheck.Describe(match, TestedGameVersion, version, hash);
                if (match == VersionMatch.Match)
                    log.Info(text);
                else
                    log.Warn(text);

                return $"{version} (file {hash.Substring(0, 12)}..., {match})";
            }
            catch (Exception ex)
            {
                log.Warn($"The game version could not be checked: {ex.GetType().Name}: {ex.Message}");
                return "unknown";
            }
        }

        /// <summary>Do all game members the mod uses still exist? false = the mod stays off.</summary>
        private bool RunSelfTest()
        {
            var problems = new List<string>();
            try
            {
                problems.AddRange(GameFields.Initialize());
                problems.AddRange(ApiRequirementCheck.FindMissing(GameApiRequirements.All()));
            }
            catch (Exception ex)
            {
                problems.Add($"The self-test could not run: {ex.GetType().Name}: {ex.Message}");
            }

            if (problems.Count == 0)
            {
                log.Info("Self-test passed: all required game members are present.");
                return true;
            }

            log.Error("Self-test FAILED. These game members are missing or have changed (probably a game update):" +
                      Environment.NewLine + "   - " + string.Join(Environment.NewLine + "   - ", problems) +
                      Environment.NewLine + "The mod switches itself off so nothing breaks. Please wait for a mod update.");
            return false;
        }

        /// <summary>
        /// Game members for an optional feature (own hint texts, Restock all). If they are missing (game update),
        /// only that feature is off; the rest of the mod keeps running. true = everything is present.
        /// </summary>
        /// <param name="feature">Name of the feature for the log.</param>
        /// <param name="fallback">What happens instead, for the log.</param>
        private bool CheckOptionalGameParts(string feature, string fallback, IEnumerable<ApiRequirement> requirements)
        {
            List<string> missing;
            try
            {
                missing = ApiRequirementCheck.FindMissing(requirements);
            }
            catch (Exception ex)
            {
                missing = new List<string> { $"The check could not run: {ex.GetType().Name}: {ex.Message}" };
            }

            if (missing.Count == 0)
                return true;

            log.Warn($"Optional feature \"{feature}\" is off (instead: {fallback}). Missing in the game:" +
                     Environment.NewLine + "   - " + string.Join(Environment.NewLine + "   - ", missing));
            return false;
        }
    }
}
