using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SmartShelfFill.Core
{
    /// <summary>Information for an error report.</summary>
    public sealed class ErrorContext
    {
        public string ModVersion { get; set; }
        public string GameInfo { get; set; }
        public int RunId { get; set; }
        public string Action { get; set; }
        public IReadOnlyList<string> RecentSteps { get; set; }
        public DateTime Time { get; set; } = DateTime.Now;
    }

    /// <summary>
    /// Builds a readable error report: what was the mod trying to do, which steps ran before,
    /// which error occurred and where in OUR code. The full stack trace follows.
    /// </summary>
    public static class ErrorReport
    {
        private const string OwnNamespace = "SmartShelfFill.";
        private const int MaxInnerExceptions = 5;

        public static string Build(Exception error, ErrorContext context)
        {
            context = context ?? new ErrorContext();
            string rule = new string('=', 78);
            var sb = new StringBuilder();

            sb.AppendLine(rule);
            sb.AppendLine($" SMART SHELF FILL - ERROR REPORT (run #{context.RunId})");
            sb.AppendLine(rule);
            sb.AppendLine(" Time:        " + context.Time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            sb.AppendLine($" Mod version: {context.ModVersion ?? "?"}");
            sb.AppendLine($" Game:        {context.GameInfo ?? "?"}");
            sb.AppendLine($" Action:      {context.Action ?? "?"}");
            sb.AppendLine(" Result:      This action was stopped. The game keeps running normally.");
            sb.AppendLine();

            sb.AppendLine(" Last steps:");
            if (context.RecentSteps == null || context.RecentSteps.Count == 0)
            {
                sb.AppendLine("   (none)");
            }
            else
            {
                foreach (string step in context.RecentSteps)
                    sb.AppendLine("   " + step);
            }
            sb.AppendLine();

            sb.AppendLine(" Error:");
            if (error == null)
            {
                sb.AppendLine("   (no exception object)");
            }
            else
            {
                int depth = 0;
                for (Exception e = error; e != null && depth < MaxInnerExceptions; e = e.InnerException, depth++)
                {
                    string prefix = depth == 0 ? "" : "caused by: ";
                    sb.AppendLine($"   {prefix}{e.GetType().FullName}: {e.Message}");

                    string ownFrame = FirstOwnFrame(e.StackTrace);
                    if (ownFrame != null)
                        sb.AppendLine($"     Location in the mod: {ownFrame}");
                }
            }
            sb.AppendLine();

            sb.AppendLine(" Full stack trace:");
            sb.AppendLine(Indent(error != null ? error.ToString() : "(no exception object)", "   "));
            sb.Append(rule);

            return sb.ToString();
        }

        /// <summary>First stack trace line that comes from this mod, without the leading "at ". null = none.</summary>
        public static string FirstOwnFrame(string stackTrace)
        {
            if (string.IsNullOrEmpty(stackTrace))
                return null;

            foreach (string rawLine in stackTrace.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Contains(OwnNamespace))
                    return line.StartsWith("at ") ? line.Substring(3) : line;
            }

            return null;
        }

        private static string Indent(string text, string prefix)
        {
            return prefix + text.Replace("\r\n", "\n").Replace("\n", Environment.NewLine + prefix);
        }
    }
}
