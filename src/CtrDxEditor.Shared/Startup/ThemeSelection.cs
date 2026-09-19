using System;

using Avalonia;
using Avalonia.Styling;

using CtrDxEditor.Content;

namespace CtrDxEditor.Startup
{
    /// <summary>Applies the theme preference to the running application.</summary>
    public static class ThemeSelection
    {
        /// <summary>The Avalonia variant for a preference; <see cref="AppTheme.System"/> follows the OS.</summary>
        /// <param name="theme">The stored preference.</param>
        /// <returns>The variant to request.</returns>
        public static ThemeVariant VariantFor(AppTheme theme)
        {
            return theme switch
            {
                AppTheme.System => ThemeVariant.Default,
                AppTheme.Light => ThemeVariant.Light,
                AppTheme.Dark => ThemeVariant.Dark,
                _ => throw new ArgumentOutOfRangeException(nameof(theme), theme, null),
            };
        }

        /// <summary>Re-themes the whole app immediately. No-op when no application is running (tests).</summary>
        /// <param name="theme">The preference to apply.</param>
        public static void Apply(AppTheme theme)
        {
            if (Application.Current is { } app)
            {
                app.RequestedThemeVariant = VariantFor(theme);
            }
        }
    }
}
