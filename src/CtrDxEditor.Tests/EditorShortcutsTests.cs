using Avalonia.Input;

using CtrDxEditor.Views;

using Xunit;

namespace CtrDxEditor.Tests
{
    /// <summary>Tests the pure keyboard-shortcut resolver that maps key chords to editor actions.</summary>
    public class EditorShortcutsTests
    {
        /// <summary>Each command-modifier chord resolves to its editor action.</summary>
        [Theory]
        [InlineData(Key.N, KeyModifiers.Control, EditorShortcut.New)]
        [InlineData(Key.O, KeyModifiers.Control, EditorShortcut.Open)]
        [InlineData(Key.S, KeyModifiers.Control, EditorShortcut.Save)]
        [InlineData(Key.S, KeyModifiers.Control | KeyModifiers.Shift, EditorShortcut.SaveAs)]
        [InlineData(Key.P, KeyModifiers.Control | KeyModifiers.Shift, EditorShortcut.Screenshot)]
        [InlineData(Key.P, KeyModifiers.Control, EditorShortcut.Playtest)]
        [InlineData(Key.W, KeyModifiers.Control, EditorShortcut.Close)]
        [InlineData(Key.Z, KeyModifiers.Control, EditorShortcut.Undo)]
        [InlineData(Key.Z, KeyModifiers.Control | KeyModifiers.Shift, EditorShortcut.Redo)]
        [InlineData(Key.A, KeyModifiers.Control, EditorShortcut.SelectAll)]
        [InlineData(Key.C, KeyModifiers.Control, EditorShortcut.Copy)]
        [InlineData(Key.X, KeyModifiers.Control, EditorShortcut.Cut)]
        [InlineData(Key.V, KeyModifiers.Control, EditorShortcut.Paste)]
        [InlineData(Key.OemPlus, KeyModifiers.Control, EditorShortcut.ZoomIn)]
        [InlineData(Key.Add, KeyModifiers.Control, EditorShortcut.ZoomIn)]
        [InlineData(Key.OemMinus, KeyModifiers.Control, EditorShortcut.ZoomOut)]
        [InlineData(Key.Subtract, KeyModifiers.Control, EditorShortcut.ZoomOut)]
        [InlineData(Key.D0, KeyModifiers.Control, EditorShortcut.ZoomFit)]
        [InlineData(Key.NumPad0, KeyModifiers.Control, EditorShortcut.ZoomFit)]
        public void ResolveCommandMapsChords(Key key, KeyModifiers modifiers, EditorShortcut expected)
        {
            Assert.Equal(expected, EditorShortcuts.ResolveCommand(key, modifiers, KeyModifiers.Control, isMacOS: false, dialogOpen: false));
        }

        /// <summary>
        /// An open modal dialog suppresses every command chord: the editor behind it is inert, so Ctrl+W
        /// must not close the level out from under the dialog, and Ctrl+N/O/Z must not mutate it either.
        /// </summary>
        [Theory]
        [InlineData(Key.W)]
        [InlineData(Key.N)]
        [InlineData(Key.O)]
        [InlineData(Key.Z)]
        [InlineData(Key.S)]
        public void OpenDialogSuppressesCommandChords(Key key)
        {
            Assert.Equal(
                EditorShortcut.None,
                EditorShortcuts.ResolveCommand(key, KeyModifiers.Control, KeyModifiers.Control, isMacOS: false, dialogOpen: true));
        }

        /// <summary>
        /// Suppression also hands the chord back to the dialog, so Ctrl+C/V/A keep working in its text
        /// fields instead of being swallowed by the global handler.
        /// </summary>
        [Theory]
        [InlineData(Key.C)]
        [InlineData(Key.V)]
        [InlineData(Key.X)]
        [InlineData(Key.A)]
        public void OpenDialogLeavesTextEditingChordsToTheDialog(Key key)
        {
            Assert.Equal(
                EditorShortcut.None,
                EditorShortcuts.ResolveCommand(key, KeyModifiers.Control, KeyModifiers.Control, isMacOS: false, dialogOpen: true));
        }

        /// <summary>With no dialog open the chords resolve as normal, so the guard is not always-on.</summary>
        [Fact]
        public void ClosedDialogLeavesCommandChordsIntact()
        {
            Assert.Equal(
                EditorShortcut.Close,
                EditorShortcuts.ResolveCommand(Key.W, KeyModifiers.Control, KeyModifiers.Control, isMacOS: false, dialogOpen: false));
        }

        /// <summary>Keys without the command modifier (bare typing, Shift-only) are never command chords.</summary>
        [Fact]
        public void ResolveCommandRequiresCommandModifier()
        {
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveCommand(Key.S, KeyModifiers.None, KeyModifiers.Control, false, dialogOpen: false));
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveCommand(Key.N, KeyModifiers.Shift, KeyModifiers.Control, false, dialogOpen: false));
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveCommand(Key.Delete, KeyModifiers.None, KeyModifiers.Control, false, dialogOpen: false));
        }

        /// <summary>The command modifier is platform-supplied: on macOS it is Meta, so Ctrl there is not a command.</summary>
        [Fact]
        public void ResolveCommandHonorsPlatformModifier()
        {
            Assert.Equal(EditorShortcut.Save, EditorShortcuts.ResolveCommand(Key.S, KeyModifiers.Meta, KeyModifiers.Meta, isMacOS: true, dialogOpen: false));
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveCommand(Key.S, KeyModifiers.Control, KeyModifiers.Meta, isMacOS: true, dialogOpen: false));
        }

        /// <summary>Ctrl+Y is an extra redo binding on Windows/Linux only; macOS uses Cmd+Shift+Z.</summary>
        [Fact]
        public void CtrlYRedoIsNonMacOnly()
        {
            Assert.Equal(EditorShortcut.Redo, EditorShortcuts.ResolveCommand(Key.Y, KeyModifiers.Control, KeyModifiers.Control, isMacOS: false, dialogOpen: false));
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveCommand(Key.Y, KeyModifiers.Meta, KeyModifiers.Meta, isMacOS: true, dialogOpen: false));
        }

        /// <summary>P splits on Shift: playtest without it, screenshot with it, so neither shadows the other.</summary>
        [Fact]
        public void ShiftSeparatesPlaytestFromScreenshot()
        {
            Assert.Equal(
                EditorShortcut.Playtest,
                EditorShortcuts.ResolveCommand(Key.P, KeyModifiers.Meta, KeyModifiers.Meta, isMacOS: true, dialogOpen: false));
            Assert.Equal(
                EditorShortcut.Screenshot,
                EditorShortcuts.ResolveCommand(Key.P, KeyModifiers.Meta | KeyModifiers.Shift, KeyModifiers.Meta, isMacOS: true, dialogOpen: false));
        }

        /// <summary>Delete and unmodified Space resolve to their editor actions.</summary>
        [Fact]
        public void ResolveLocalMapsDeleteAndSpace()
        {
            Assert.Equal(EditorShortcut.Delete, EditorShortcuts.ResolveLocal(Key.Delete, KeyModifiers.None, textInputFocused: false, deleteKey: Key.Delete));
            Assert.Equal(
                EditorShortcut.ToggleAnimationPreview,
                EditorShortcuts.ResolveLocal(Key.Space, KeyModifiers.None, textInputFocused: false, deleteKey: Key.Delete));
        }

        /// <summary>Each platform gets one delete key: Backspace on macOS and in the browser, Delete elsewhere.</summary>
        [Theory]
        [InlineData(true, false, Key.Back)]
        [InlineData(false, true, Key.Back)]
        [InlineData(false, false, Key.Delete)]
        public void DeleteKeyDependsOnPlatform(bool isMacOS, bool isBrowser, Key expected)
        {
            Assert.Equal(expected, EditorShortcuts.DeleteKeyFor(isMacOS, isBrowser));
        }

        /// <summary>With Backspace as the platform delete key, Backspace deletes and Delete does nothing.</summary>
        [Fact]
        public void BackspacePlatformDeletesOnlyOnBackspace()
        {
            Assert.Equal(EditorShortcut.Delete, EditorShortcuts.ResolveLocal(Key.Back, KeyModifiers.None, textInputFocused: false, deleteKey: Key.Back));
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveLocal(Key.Delete, KeyModifiers.None, textInputFocused: false, deleteKey: Key.Back));
        }

        /// <summary>With Delete as the platform delete key, Backspace does nothing.</summary>
        [Fact]
        public void DeletePlatformIgnoresBackspace()
        {
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveLocal(Key.Back, KeyModifiers.None, textInputFocused: false, deleteKey: Key.Delete));
        }

        /// <summary>
        /// The delete key yields to a focused text input: in an empty field the TextBox leaves it unhandled, and
        /// it must not fall through and delete the selected object.
        /// </summary>
        [Theory]
        [InlineData(Key.Back)]
        [InlineData(Key.Delete)]
        public void DeleteKeyYieldsToTextInput(Key deleteKey)
        {
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveLocal(deleteKey, KeyModifiers.None, textInputFocused: true, deleteKey: deleteKey));
        }

        /// <summary>Space toggles preview only when no text input is focused, so it still types spaces in fields.</summary>
        [Fact]
        public void SpaceYieldsToTextInput()
        {
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveLocal(Key.Space, KeyModifiers.None, textInputFocused: true, deleteKey: Key.Delete));
        }

        /// <summary>A modified Space (e.g. Ctrl+Space) is not the preview toggle.</summary>
        [Fact]
        public void ModifiedSpaceIsNotAShortcut()
        {
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveLocal(Key.Space, KeyModifiers.Control, textInputFocused: false, deleteKey: Key.Delete));
        }

        /// <summary>The local resolver ignores command chords so it can't double-fire with the global handler.</summary>
        [Fact]
        public void ResolveLocalIgnoresCommandChords()
        {
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveLocal(Key.S, KeyModifiers.Control, textInputFocused: false, deleteKey: Key.Delete));
        }
    }
}
