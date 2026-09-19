using System;
using System.IO;

namespace CtrDxEditor.Content
{
    /// <summary>Where this session keeps its recovery snapshot and playtest session folders.</summary>
    /// <param name="RecoveryPath">The recovery file written this session.</param>
    /// <param name="RecoveryFallbackPath">An older location still read once, so a snapshot survives a folder change; null when there is none.</param>
    /// <param name="PlaytestRoot">Container for playtest session folders; null uses the system temp default.</param>
    /// <param name="ConfiguredFolder">The folder the user picked, even when unusable; null when unset.</param>
    /// <param name="ConfiguredUnavailable">True when a folder was picked but is missing or unwritable, so defaults are in use.</param>
    public sealed record TempLocations(
        string RecoveryPath,
        string? RecoveryFallbackPath,
        string? PlaytestRoot,
        string? ConfiguredFolder,
        bool ConfiguredUnavailable);

    /// <summary>Resolves <see cref="TempLocations"/> from the temp-folder preference.</summary>
    public static class TempLocation
    {
        /// <summary>File name of the recovery snapshot, in whichever folder holds it.</summary>
        public const string RecoveryFileName = "recovery.json";

        /// <summary>Resolves the session's locations, falling back to defaults when the picked folder cannot be used.</summary>
        /// <param name="configured">The <c>tempFolder</c> preference, or null.</param>
        /// <param name="defaultDataDir">The user data directory that held recovery before the preference existed.</param>
        /// <param name="isUsable">Whether a folder exists and accepts writes.</param>
        /// <returns>The locations this session uses.</returns>
        public static TempLocations Resolve(string? configured, string defaultDataDir, Func<string, bool> isUsable)
        {
            string defaultRecovery = Path.Combine(defaultDataDir, RecoveryFileName);
            if (string.IsNullOrWhiteSpace(configured))
            {
                return new(defaultRecovery, null, null, null, false);
            }
            return isUsable(configured)
                ? new(Path.Combine(configured, RecoveryFileName), defaultRecovery, configured, configured, false)
                : new(defaultRecovery, null, null, configured, true);
        }
    }
}
