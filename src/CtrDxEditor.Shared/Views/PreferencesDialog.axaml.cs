using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

using AvaloniaDialogs.Views;

using CtrDxEditor.ViewModels;

namespace CtrDxEditor.Views
{
    /// <summary>Edit ▸ Preferences. Changes apply live, so the only action is Close.</summary>
    public partial class PreferencesDialog : BaseDialog
    {
        // Below this width the section rail is hidden and the sections read as one scrolling list.
        private const double RailMinWidth = 600;

        /// <summary>Creates the dialog.</summary>
        public PreferencesDialog()
        {
            AvaloniaXamlLoader.Load(this);
            SizeChanged += (_, e) => this.FindControl<ListBox>("SectionRail")!.IsVisible = e.NewSize.Width >= RailMinWidth;
        }

        private void SectionRail_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (sender is ListBox { SelectedItem: ListBoxItem { Tag: string target } }
                && this.FindControl<Control>(target) is { } section)
            {
                section.BringIntoView();
            }
        }

        private void Preset_Click(object? sender, RoutedEventArgs e)
        {
            if (sender is Button { Tag: string text } && int.TryParse(text, out int size)
                && DataContext is PreferencesViewModel vm)
            {
                vm.SetGridSizePreset(size);
            }
        }

        private void Close_Click(object? sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
