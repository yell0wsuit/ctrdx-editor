using System;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

using AvaloniaDialogs.Views;

using CtrDxEditor.Rendering;
using CtrDxEditor.ViewModels;

namespace CtrDxEditor.Views
{
    // Keyboard shortcut wiring. Resolution is pure (see EditorShortcuts); this file only routes the two
    // phases into that resolver and executes the resolved command against the view's handlers.
    public partial class MainView
    {
        // The command modifier for menu shortcuts: Cmd on macOS, Ctrl elsewhere.
        private static readonly KeyModifiers CmdModifier =
            OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;

        // Delete and Space stay on the bubble path so they yield to text editing and focused-button activation:
        // a focused TextBox marks them Handled first, and this handler (handledEventsToo defaults false) never
        // sees them - which is exactly what we want.
        //
        // Enter is the exception and runs in the tunnel phase: a multi-line field (AcceptsReturn) would
        // otherwise insert a new line and swallow it. Taking it first gives every field the same rule - Enter
        // leaves, Shift+Enter falls through to the field as a new line. Inputs with their own Enter (inline
        // tutorial text, layer rename) commit on losing focus, so leaving them this way commits too.
        private void WireLocalShortcuts()
        {
            KeyDown += (_, e) =>
            {
                if (e.Key != Key.Enter)
                {
                    RunLocalShortcut(e);
                }
            };
            AddHandler(KeyDownEvent, OnTunnelEnterKeyDown, RoutingStrategies.Tunnel);
        }

        private void OnTunnelEnterKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && !_touchSeen)
            {
                RunLocalShortcut(e);
            }
        }

        private void RunLocalShortcut(KeyEventArgs e)
        {
            if (TryRunShortcut(EditorShortcuts.ResolveLocal(e.Key, e.KeyModifiers, IsTextInputFocused(e.Source))))
            {
                e.Handled = true;
            }
        }

        // Registers the command chords at the TopLevel in the tunnel phase, before any focused child can
        // swallow them, so they fire regardless of focus. The TopLevel differs per attach, so this pairs with
        // UnregisterGlobalShortcuts across the visual-tree lifecycle rather than living in the constructor.
        private void RegisterGlobalShortcuts()
        {
            TopLevel.GetTopLevel(this)?.AddHandler(
                KeyDownEvent, OnTopLevelKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);
        }

        private void UnregisterGlobalShortcuts()
        {
            TopLevel.GetTopLevel(this)?.RemoveHandler(KeyDownEvent, OnTopLevelKeyDown);
        }

        // A dialog hosted in this same TopLevel is modal over the editor, so the chords stand down while one
        // is up - same reasoning as DialogOwnsDrop, and the handler above deliberately sees keys the dialog
        // has already handled, so nothing else would stop them.
        private bool DialogOwnsKeyboard => IsDialogOpen;

        /// <summary>Whether a dialog is currently up in this view's dialog host.</summary>
        internal bool IsDialogOpen => this.FindControl<ReactiveDialogHost>("DialogHost")?.IsOpen == true;

        private void OnTopLevelKeyDown(object? sender, KeyEventArgs e)
        {
            if (TryRunShortcut(EditorShortcuts.ResolveCommand(
                e.Key, e.KeyModifiers, CmdModifier, OperatingSystem.IsMacOS(), DialogOwnsKeyboard, IsTextInputFocused(e.Source))))
            {
                e.Handled = true;
            }
        }

        // Executes a resolved shortcut against the view's handlers, applying availability guards (a document
        // is open, undo/redo exists). Returns true only when the command actually ran, so the key is marked
        // Handled only then and otherwise keeps routing to the focused element.
        private bool TryRunShortcut(EditorShortcut shortcut)
        {
            switch (shortcut)
            {
                case EditorShortcut.New:
                    New_Click(this, new RoutedEventArgs());
                    return true;
                case EditorShortcut.Open:
                    Open_Click(this, new RoutedEventArgs());
                    return true;
                case EditorShortcut.Save when DataContext is EditorViewModel { HasDocument: true, CanSaveInPlace: true }:
                    Save_Click(this, new RoutedEventArgs());
                    return true;
                case EditorShortcut.SaveAs when DataContext is EditorViewModel { HasDocument: true }:
                    SaveAs_Click(this, new RoutedEventArgs());
                    return true;
                case EditorShortcut.Screenshot when DataContext is EditorViewModel { HasDocument: true }:
                    Screenshot_Click(this, new RoutedEventArgs());
                    return true;
                // Guarded by the same gate as the menu item, so the chord cannot reach the locate dialog
                // through a command the user can see is disabled.
                case EditorShortcut.Playtest when DataContext is EditorViewModel { CanPlaytest: true, CanLaunchPlaytest: true }:
                    Playtest_Click(this, new RoutedEventArgs());
                    return true;
                case EditorShortcut.Close when DataContext is EditorViewModel { HasDocument: true }:
                    Close_Click(this, new RoutedEventArgs());
                    return true;
                case EditorShortcut.Undo when DataContext is EditorViewModel { CanUndo: true } undoVm:
                    undoVm.Undo();
                    return true;
                case EditorShortcut.Redo when DataContext is EditorViewModel { CanRedo: true } redoVm:
                    redoVm.Redo();
                    return true;
                case EditorShortcut.SelectAll when DataContext is EditorViewModel { CanSelectAllObjects: true } selectVm:
                    selectVm.SelectAllObjects();
                    return true;
                case EditorShortcut.Copy when DataContext is EditorViewModel { CanCopySelection: true } copyVm:
                    Copy_Click(copyVm, new RoutedEventArgs());
                    return true;
                case EditorShortcut.Cut when DataContext is EditorViewModel { CanCutSelection: true } cutVm:
                    Cut_Click(cutVm, new RoutedEventArgs());
                    return true;
                case EditorShortcut.Paste when DataContext is EditorViewModel { CanPaste: true } pasteVm:
                    Paste_Click(pasteVm, new RoutedEventArgs());
                    return true;
                case EditorShortcut.ZoomIn when DataContext is EditorViewModel { HasDocument: true }:
                    this.FindControl<LevelCanvas>("Canvas")!.ZoomBy(1.2);
                    return true;
                case EditorShortcut.ZoomOut when DataContext is EditorViewModel { HasDocument: true }:
                    this.FindControl<LevelCanvas>("Canvas")!.ZoomBy(1 / 1.2);
                    return true;
                case EditorShortcut.ZoomFit when DataContext is EditorViewModel { HasDocument: true }:
                    this.FindControl<LevelCanvas>("Canvas")!.FitToView();
                    return true;
                case EditorShortcut.Delete when DataContext is EditorViewModel { HasDocument: true } deleteVm:
                    if (deleteVm.SelectedLayers.Count > 0)
                    {
                        LayerDeleteActive_Click(this, new RoutedEventArgs());
                    }
                    else if (deleteVm.CanDeleteSelection)
                    {
                        deleteVm.DeleteSelected();
                        this.FindControl<LevelCanvas>("Canvas")!.InvalidateVisual();
                    }
                    else
                    {
                        return false;
                    }
                    return true;
                case EditorShortcut.ToggleAnimationPreview when DataContext is EditorViewModel { CanToggleAnimationPreview: true } previewVm:
                    previewVm.ToggleAnimationPreviewAll();
                    return true;
                // Fields write through on every keystroke, so leaving keeps the edit; NumericUpDown commits its
                // typed text when it loses focus. A dialog's own fields are left alone: Enter belongs to it.
                case EditorShortcut.LeaveTextInput when !IsDialogOpen:
                    _ = _canvas.Focus();
                    return true;
                case EditorShortcut.None:
                case EditorShortcut.Save:
                case EditorShortcut.SaveAs:
                case EditorShortcut.Screenshot:
                case EditorShortcut.Playtest:
                case EditorShortcut.Close:
                case EditorShortcut.Undo:
                case EditorShortcut.Redo:
                case EditorShortcut.SelectAll:
                case EditorShortcut.Copy:
                case EditorShortcut.Cut:
                case EditorShortcut.Paste:
                case EditorShortcut.ZoomIn:
                case EditorShortcut.ZoomOut:
                case EditorShortcut.ZoomFit:
                case EditorShortcut.Delete:
                case EditorShortcut.ToggleAnimationPreview:
                case EditorShortcut.LeaveTextInput:
                default:
                    return false;
            }
        }

        private static bool IsTextInputFocused(object? source)
        {
            return (source as Visual)?.FindAncestorOfType<TextBox>(includeSelf: true) is not null;
        }
    }
}
