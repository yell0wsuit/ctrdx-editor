using System;

namespace CtrDxEditor.Content
{
    /// <summary>The editor's color theme preference.</summary>
    public enum AppTheme
    {
        /// <summary>Follow the operating system's light/dark setting.</summary>
        System,

        /// <summary>Always light.</summary>
        Light,

        /// <summary>Always dark (the default, matching the editor before the preference existed).</summary>
        Dark,
    }

    /// <summary>Lenient string form of <see cref="AppTheme"/> for persisted settings.</summary>
    /// <remarks>
    /// Parsed by hand rather than with a JSON enum converter: an unknown enum string makes the converter
    /// throw, and the settings stores answer a <c>JsonException</c> by returning empty settings - which
    /// would silently drop the content path over a typo in one field.
    /// </remarks>
    public static class AppThemeNames
    {
        /// <summary>Parses a stored theme name; anything unrecognized (including null) is <see cref="AppTheme.Dark"/>.</summary>
        public static AppTheme Parse(string? name)
        {
            return name?.Trim().ToLowerInvariant() switch
            {
                "system" => AppTheme.System,
                "light" => AppTheme.Light,
                _ => AppTheme.Dark,
            };
        }

        /// <summary>Formats a theme as its lowercase stored name.</summary>
        public static string Format(AppTheme theme)
        {
            return theme switch
            {
                AppTheme.System => "system",
                AppTheme.Light => "light",
                AppTheme.Dark => "dark",
                _ => throw new ArgumentOutOfRangeException(nameof(theme), theme, null),
            };
        }
    }
}
