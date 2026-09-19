using System;
using System.Threading.Tasks;

using CtrDxEditor.Content;

namespace CtrDxEditor.ViewModels
{
    /// <summary>Platform and UI services the Preferences view model calls out to.</summary>
    public sealed class PreferencesHost
    {
        /// <summary>Re-themes the running app.</summary>
        public required Action<AppTheme> ApplyTheme { get; init; }

        /// <summary>This session's resolved temp locations; null on heads without a filesystem, hiding the Paths section.</summary>
        public TempLocations? TempLocations { get; init; }

        /// <summary>Whether this head checks for updates at all (false in the browser).</summary>
        public bool CanCheckForUpdates { get; init; }

        /// <summary>Shows a folder picker; returns a local path, or null when cancelled.</summary>
        public Func<Task<string?>>? PickFolder { get; init; }

        /// <summary>Runs the existing locate-DX flow (which persists the pick); returns the path, or null when cancelled.</summary>
        public Func<Task<string?>>? PickDxExecutable { get; init; }
    }
}
