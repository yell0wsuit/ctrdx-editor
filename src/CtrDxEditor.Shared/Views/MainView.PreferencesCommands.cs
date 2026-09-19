using System.Collections.Generic;
using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

using CtrDxEditor.Localization;
using CtrDxEditor.Rendering;
using CtrDxEditor.Startup;
using CtrDxEditor.ViewModels;

namespace CtrDxEditor.Views
{
    // Edit ▸ Preferences: builds the view model with this view's pickers and shows the dialog.
    public partial class MainView
    {
        /// <summary>Opens Preferences over the editor.</summary>
        /// <param name="sender">Menu item, drawer row or shortcut that raised the event.</param>
        /// <param name="e">Click event data.</param>
        private async void Preferences_Click(object? sender, RoutedEventArgs e)
        {
            if (DataContext is not EditorViewModel vm)
            {
                return;
            }
            PreferencesViewModel prefs = new(vm, new PreferencesHost
            {
                ApplyTheme = ThemeSelection.Apply,
                TempLocations = vm.TempLocations,
                CanCheckForUpdates = vm.CanCheckForUpdates,
                PickFolder = PickFolderAsync,
                PickDxExecutable = vm.CanSetDxLocation ? () => PickDxExecutableAsync(vm) : null,
            });
            _ = await new PreferencesDialog { DataContext = prefs }.ShowAsync();
            _ = this.FindControl<LevelCanvas>("Canvas")?.Focus();
        }

        private async Task<string?> PickFolderAsync()
        {
            if (TopLevel.GetTopLevel(this)?.StorageProvider is not { CanPickFolder: true } storage)
            {
                return null;
            }
            IReadOnlyList<IStorageFolder> folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                AllowMultiple = false,
                Title = Localizer.Get("Dialog.Preferences.Paths.Change"),
            });
            return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
        }
    }
}
