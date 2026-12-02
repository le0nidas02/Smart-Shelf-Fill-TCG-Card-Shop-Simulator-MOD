using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace SmartShelfFill.Core
{
    /// <summary>Storage for the run marker: a small text file in the mod, memory in the tests.</summary>
    public interface IMarkerStore
    {
        void Write(string content);

        /// <summary>Reads the marker (null = none) and deletes it.</summary>
        string ReadAndDelete();
    }

    /// <summary>
    /// Detects crashes DURING a run.
    /// A marker is written before the run and deleted afterwards. If the game crashes in the middle of a run
    /// (when the mod cannot write to the log any more), the marker stays and is reported on the next start.
    /// Read/write problems never disturb the game; they are kept in <see cref="LastProblem"/>.
    /// </summary>
    public sealed class RunMarker
    {
        private readonly IMarkerStore store;

        public RunMarker(IMarkerStore store)
        {
            this.store = store;
        }

        /// <summary>Last file problem (for information only); null = none.</summary>
        public string LastProblem { get; private set; }

        public void Begin(int runId, string action, DateTime time)
        {
            string started = time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            Safely(() => store.Write($"Run #{runId}, started {started}: {action}"));
        }

        public void End()
        {
            Safely(() => store.ReadAndDelete());
        }

        /// <summary>
        /// Call at game start. Returns a readable note if the last run never finished, otherwise null.
        /// </summary>
        public string CheckPreviousSession()
        {
            string leftover = null;
            Safely(() => leftover = store.ReadAndDelete());

            if (string.IsNullOrWhiteSpace(leftover))
                return null;

            return "A run did not finish during the last session. The game probably crashed or was closed " +
                   "while it was running. Affected: " + leftover.Trim();
        }

        private void Safely(Action action)
        {
            if (store == null)
                return;

            try
            {
                action();
            }
            catch (Exception ex)
            {
                LastProblem = ex.GetType().Name + ": " + ex.Message;
            }
        }
    }

    /// <summary>Run marker stored as a small text file.</summary>
    public sealed class FileMarkerStore : IMarkerStore
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false);

        public FileMarkerStore(string filePath)
        {
            FilePath = filePath;
        }

        public string FilePath { get; }

        public void Write(string content)
        {
            string directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            File.WriteAllText(FilePath, content, Utf8);
        }

        public string ReadAndDelete()
        {
            if (!File.Exists(FilePath))
                return null;

            string content = File.ReadAllText(FilePath, Utf8);
            File.Delete(FilePath);
            return content;
        }
    }
}
