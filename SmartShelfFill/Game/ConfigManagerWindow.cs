using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;

namespace SmartShelfFill.Game
{
    /// <summary>
    /// Is the F1 menu (BepInEx Configuration Manager) open right now? If so, the keys are ignored because the key may
    /// be being rebound there. The Configuration Manager sets no game state that PlayerGuard could see.
    /// (The ShopOS tablet does not need this: Tablet.Open calls OnEnterPhoneScreenMode, and PlayerGuard checks phone mode.)
    ///
    /// Soft dependency: without the Configuration Manager the menu is simply never open. No reference to its DLL,
    /// only the public property "DisplayingWindow" via reflection (verified in v19.1).
    /// </summary>
    internal sealed class ConfigManagerWindow
    {
        internal const string ConfigManagerGuid = "com.bepis.bepinex.configurationmanager";

        private bool lookedUp;
        private BaseUnityPlugin manager;
        private PropertyInfo displayingWindow;

        internal bool IsOpen()
        {
            try
            {
                if (!lookedUp)
                    LookUp();

                if (manager == null || displayingWindow == null)
                    return false;

                return displayingWindow.GetValue(manager, null) is bool open && open;
            }
            catch (Exception)
            {
                return false; // when in doubt, do not block
            }
        }

        /// <summary>Runs once on the first key press, when all plugins are certainly loaded.</summary>
        private void LookUp()
        {
            lookedUp = true;

            if (!Chainloader.PluginInfos.TryGetValue(ConfigManagerGuid, out PluginInfo info) || info == null || info.Instance == null)
                return;

            manager = info.Instance;
            displayingWindow = manager.GetType().GetProperty("DisplayingWindow", BindingFlags.Public | BindingFlags.Instance);
        }
    }
}
