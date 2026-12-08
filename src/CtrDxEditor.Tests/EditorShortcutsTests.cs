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
            Assert.Equal(expected, EditorShortcuts.ResolveCommand(key, modifiers, KeyModifiers.Control, isMacOS: false, dialogOpen: false, textInputFocused: false));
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
                EditorShortcuts.ResolveCommand(key, KeyModifiers.Control, KeyModifiers.Control, isMacOS: false, dialogOpen: true, textInputFocused: false));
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
                EditorShortcuts.ResolveCommand(key, KeyModifiers.Control, KeyModifiers.Control, isMacOS: false, dialogOpen: true, textInputFocused: false));
        }

        /// <summary>With no dialog open the chords resolve as normal, so the guard is not always-on.</summary>
        [Fact]
        public void ClosedDialogLeavesCommandChordsIntact()
        {
            Assert.Equal(
                EditorShortcut.Close,
                EditorShortcuts.ResolveCommand(Key.W, KeyModifiers.Control, KeyModifiers.Control, isMacOS: false, dialogOpen: false, textInputFocused: false));
        }

        /// <summary>Keys without the command modifier (bare typing, Shift-only) are never command chords.</summary>
        [Fact]
        public void ResolveCommandRequiresCommandModifier()
        {
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveCommand(Key.S, KeyModifiers.None, KeyModifiers.Control, false, dialogOpen: false, textInputFocused: false));
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveCommand(Key.N, KeyModifiers.Shift, KeyModifiers.Control, false, dialogOpen: false, textInputFocused: false));
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveCommand(Key.Delete, KeyModifiers.None, KeyModifiers.Control, false, dialogOpen: false, textInputFocused: false));
        }

        /// <summary>The command modifier is platform-supplied: on macOS it is Meta, so Ctrl there is not a command.</summary>
        [Fact]
        public void ResolveCommandHonorsPlatformModifier()
        {
            Assert.Equal(EditorShortcut.Save, EditorShortcuts.ResolveCommand(Key.S, KeyModifiers.Meta, KeyModifiers.Meta, isMacOS: true, dialogOpen: false, textInputFocused: false));
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveCommand(Key.S, KeyModifiers.Control, KeyModifiers.Meta, isMacOS: true, dialogOpen: false, textInputFocused: false));
        }

        /// <summary>Ctrl+Y is an extra redo binding on Windows/Linux only; macOS uses Cmd+Shift+Z.</summary>
        [Fact]
        public void CtrlYRedoIsNonMacOnly()
        {
            Assert.Equal(EditorShortcut.Redo, EditorShortcuts.ResolveCommand(Key.Y, KeyModifiers.Control, KeyModifiers.Control, isMacOS: false, dialogOpen: false, textInputFocused: false));
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveCommand(Key.Y, KeyModifiers.Meta, KeyModifiers.Meta, isMacOS: true, dialogOpen: false, textInputFocused: false));
        }

        /// <summary>P splits on Shift: playtest without it, screenshot with it, so neither shadows the other.</summary>
        [Fact]
        public void ShiftSeparatesPlaytestFromScreenshot()
        {
            Assert.Equal(
                EditorShortcut.Playtest,
                EditorShortcuts.ResolveCommand(Key.P, KeyModifiers.Meta, KeyModifiers.Meta, isMacOS: true, dialogOpen: false, textInputFocused: false));
            Assert.Equal(
                EditorShortcut.Screenshot,
                EditorShortcuts.ResolveCommand(Key.P, KeyModifiers.Meta | KeyModifiers.Shift, KeyModifiers.Meta, isMacOS: true, dialogOpen: false, textInputFocused: false));
        }

        /// <summary>
        /// A focused text field owns the text-editing chords, so Ctrl+A selects its text instead of every
        /// object on the canvas, and Ctrl+Z undoes typing instead of the last level edit.
        /// </summary>
        [Theory]
        [InlineData(Key.A, KeyModifiers.Control)]
        [InlineData(Key.C, KeyModifiers.Control)]
        [InlineData(Key.X, KeyModifiers.Control)]
        [InlineData(Key.V, KeyModifiers.Control)]
        [InlineData(Key.Z, KeyModifiers.Control)]
        [InlineData(Key.Z, KeyModifiers.Control | KeyModifiers.Shift)]
        [InlineData(Key.Y, KeyModifiers.Control)]
        public void FocusedTextInputOwnsTextEditingChords(Key key, KeyModifiers modifiers)
        {
            Assert.Equal(
                EditorShortcut.None,
                EditorShortcuts.ResolveCommand(key, modifiers, KeyModifiers.Control, isMacOS: false, dialogOpen: false, textInputFocused: true));
        }

        /// <summary>Chords with no text-editing meaning keep working while a text field is focused.</summary>
        [Theory]
        [InlineData(Key.S, KeyModifiers.Control, EditorShortcut.Save)]
        [InlineData(Key.S, KeyModifiers.Control | KeyModifiers.Shift, EditorShortcut.SaveAs)]
        [InlineData(Key.N, KeyModifiers.Control, EditorShortcut.New)]
        [InlineData(Key.O, KeyModifiers.Control, EditorShortcut.Open)]
        [InlineData(Key.W, KeyModifiers.Control, EditorShortcut.Close)]
        [InlineData(Key.P, KeyModifiers.Control, EditorShortcut.Playtest)]
        [InlineData(Key.OemPlus, KeyModifiers.Control, EditorShortcut.ZoomIn)]
        [InlineData(Key.D0, KeyModifiers.Control, EditorShortcut.ZoomFit)]
        public void FocusedTextInputKeepsOtherCommandChords(Key key, KeyModifiers modifiers, EditorShortcut expected)
        {
            Assert.Equal(
                expected,
                EditorShortcuts.ResolveCommand(key, modifiers, KeyModifiers.Control, isMacOS: false, dialogOpen: false, textInputFocused: true));
        }

        /// <summary>Delete yields to a focused text field so it never deletes canvas objects while typing.</summary>
        [Fact]
        public void DeleteYieldsToTextInput()
        {
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveLocal(Key.Delete, KeyModifiers.None, textInputFocused: true));
        }

        /// <summary>Enter in a focused text input leaves it.</summary>
        [Fact]
        public void EnterLeavesFocusedTextInput()
        {
            Assert.Equal(
                EditorShortcut.LeaveTextInput,
                EditorShortcuts.ResolveLocal(Key.Enter, KeyModifiers.None, textInputFocused: true));
        }

        /// <summary>Enter outside a text input, or with a modifier (Shift+Enter), is not a shortcut.</summary>
        [Fact]
        public void EnterOutsideTextInputIsNotAShortcut()
        {
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveLocal(Key.Enter, KeyModifiers.None, textInputFocused: false));
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveLocal(Key.Enter, KeyModifiers.Shift, textInputFocused: true));
        }

        /// <summary>Delete and unmodified Space resolve to their editor actions.</summary>
        [Fact]
        public void ResolveLocalMapsDeleteAndSpace()
        {
            Assert.Equal(EditorShortcut.Delete, EditorShortcuts.ResolveLocal(Key.Delete, KeyModifiers.None, textInputFocused: false));
            Assert.Equal(
                EditorShortcut.ToggleAnimationPreview,
                EditorShortcuts.ResolveLocal(Key.Space, KeyModifiers.None, textInputFocused: false));
        }

        /// <summary>Space toggles preview only when no text input is focused, so it still types spaces in fields.</summary>
        [Fact]
        public void SpaceYieldsToTextInput()
        {
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveLocal(Key.Space, KeyModifiers.None, textInputFocused: true));
        }

        /// <summary>A modified Space (e.g. Ctrl+Space) is not the preview toggle.</summary>
        [Fact]
        public void ModifiedSpaceIsNotAShortcut()
        {
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveLocal(Key.Space, KeyModifiers.Control, textInputFocused: false));
        }

        /// <summary>The local resolver ignores command chords so it can't double-fire with the global handler.</summary>
        [Fact]
        public void ResolveLocalIgnoresCommandChords()
        {
            Assert.Equal(EditorShortcut.None, EditorShortcuts.ResolveLocal(Key.S, KeyModifiers.Control, textInputFocused: false));
        }
    }
}
