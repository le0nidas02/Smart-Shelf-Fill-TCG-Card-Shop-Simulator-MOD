using System;
using System.Globalization;
using BepInEx.Logging;
using SmartShelfFill.Core;

namespace SmartShelfFill.Logging
{
    /// <summary>
    /// Writes every message twice:
    ///  1. to the regular BepInEx log (LogOutput.log, like all mods),
    ///  2. to the mod's own file BepInEx\SmartShelfFill\SmartShelfFill.log. It contains only this mod's messages,
    ///     with date and time, including full error reports. Size is limited (see <see cref="RotatingFileLog"/>).
    /// </summary>
    internal sealed class ModLog
    {
        private readonly ManualLogSource bepInEx;
        private readonly RotatingFileLog file;
        private readonly Func<bool> debugEnabled;

        internal ModLog(ManualLogSource bepInEx, string filePath, Func<bool> debugEnabled)
        {
            this.bepInEx = bepInEx;
            file = new RotatingFileLog(filePath);
            this.debugEnabled = debugEnabled ?? (() => false);
        }

        internal string FilePath => file.FilePath;

        internal bool DebugEnabled => debugEnabled();

        internal void Info(string message)
        {
            bepInEx.LogInfo(message);
            WriteToFile("INFO ", message);
        }

        internal void Warn(string message)
        {
            bepInEx.LogWarning(message);
            WriteToFile("WARN ", message);
        }

        internal void Error(string message)
        {
            bepInEx.LogError(message);
            WriteToFile("ERROR", message);
        }

        /// <summary>Only when DebugLogging is enabled in the config.</summary>
        internal void Debug(string message)
        {
            if (!DebugEnabled)
                return;
            bepInEx.LogInfo(message);
            WriteToFile("DEBUG", message);
        }

        private void WriteToFile(string level, string message)
        {
            file.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) + $" [{level}] {message}");
        }
    }
}
