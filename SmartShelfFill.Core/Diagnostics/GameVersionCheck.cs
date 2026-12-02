using System;
using System.Security.Cryptography;
using System.Text;

namespace SmartShelfFill.Core
{
    public enum VersionMatch
    {
        /// <summary>Exactly the game file the mod was developed and tested against.</summary>
        Match,

        /// <summary>Different game version.</summary>
        DifferentVersion,

        /// <summary>Same version number but a changed game file (e.g. a hotfix without a new number).</summary>
        DifferentFile,

        /// <summary>Could not be checked.</summary>
        Unknown
    }

    /// <summary>
    /// Compares the installed game with the build the mod was tested against (version and SHA-256 of Assembly-CSharp.dll).
    /// </summary>
    public static class GameVersionCheck
    {
        public static string Sha256Hex(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(data ?? new byte[0]);
                var sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash)
                    sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public static VersionMatch Compare(string expectedVersion, string expectedHash, string actualVersion, string actualHash)
        {
            if (string.IsNullOrEmpty(actualVersion) || string.IsNullOrEmpty(actualHash))
                return VersionMatch.Unknown;

            if (string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                return VersionMatch.Match;

            return actualVersion == expectedVersion ? VersionMatch.DifferentFile : VersionMatch.DifferentVersion;
        }

        public static string Describe(VersionMatch match, string expectedVersion, string actualVersion, string actualHash)
        {
            string shortHash = string.IsNullOrEmpty(actualHash) ? "?" : actualHash.Substring(0, Math.Min(12, actualHash.Length)) + "...";

            switch (match)
            {
                case VersionMatch.Match:
                    return $"Game {actualVersion} (file {shortHash}) matches the mod.";
                case VersionMatch.DifferentVersion:
                    return $"WARNING: game {actualVersion} instead of {expectedVersion}. The mod was tested with {expectedVersion} " +
                           "and may misbehave. The start-up self-test reports anything that is missing.";
                case VersionMatch.DifferentFile:
                    return $"WARNING: game file changed (same version {actualVersion}, file {shortHash}). " +
                           "Probably a hotfix. The start-up self-test reports anything that is missing.";
                default:
                    return "The game version could not be checked.";
            }
        }
    }
}
