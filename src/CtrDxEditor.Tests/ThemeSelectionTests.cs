using Avalonia.Styling;

using CtrDxEditor.Content;
using CtrDxEditor.Startup;

using Xunit;

namespace CtrDxEditor.Tests
{
    /// <summary>Maps the stored theme preference onto Avalonia theme variants.</summary>
    public class ThemeSelectionTests
    {
        /// <summary>System follows the OS (Default); Light and Dark are forced.</summary>
        [Fact]
        public void MapsEachPreference()
        {
            Assert.Equal(ThemeVariant.Default, ThemeSelection.VariantFor(AppTheme.System));
            Assert.Equal(ThemeVariant.Light, ThemeSelection.VariantFor(AppTheme.Light));
            Assert.Equal(ThemeVariant.Dark, ThemeSelection.VariantFor(AppTheme.Dark));
        }
    }
}
