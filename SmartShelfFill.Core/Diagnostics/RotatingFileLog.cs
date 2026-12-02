using System;
using System.IO;
using System.Text;

namespace SmartShelfFill.Core
{
    /// <summary>
    /// The mod's own log file (in addition to the BepInEx log), so mod messages and error reports are easy to find.
    ///
    ///  - Every line is written immediately and the file is closed again:
    ///    nothing is lost in a crash, and no file handles stay open.
    ///  - Size limit: when the file gets too big, it becomes "*.old" (replacing the previous .old file).
    ///    So there are at most two files with about 2 x maxBytes in total.
    ///  - Write problems never throw into the game; they are kept in <see cref="LastProblem"/>.
    /// </summary>
    public sealed class RotatingFileLog
    {
        public const long DefaultMaxBytes = 1024 * 1024;

        private static readonly Encoding Utf8 = new UTF8Encoding(false);

        public RotatingFileLog(string filePath, long maxBytes = DefaultMaxBytes)
        {
            FilePath = filePath;
            MaxBytes = maxBytes > 0 ? maxBytes : DefaultMaxBytes;
        }

        public string FilePath { get; }

        public long MaxBytes { get; }

        public string OldFilePath => FilePath + ".old";

        public string LastProblem { get; private set; }

        public void Append(string text)
        {
            try
            {
                string directory = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                if (File.Exists(FilePath) && new FileInfo(FilePath).Length >= MaxBytes)
                {
                    if (File.Exists(OldFilePath))
                        File.Delete(OldFilePath);
                    File.Move(FilePath, OldFilePath);
                }

                File.AppendAllText(FilePath, text + Environment.NewLine, Utf8);
            }
            catch (Exception ex)
            {
                LastProblem = ex.GetType().Name + ": " + ex.Message;
            }
        }
    }
}
