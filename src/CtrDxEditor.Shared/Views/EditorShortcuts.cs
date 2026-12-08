using Avalonia.Input;

namespace CtrDxEditor.Views
{
    /// <summary>An editor action that a keyboard shortcut can trigger.</summary>
    public enum EditorShortcut
    {
        /// <summary>No shortcut matched.</summary>
        None,

        /// <summary>Create a new level.</summary>
        New,

        /// <summary>Open a level from disk.</summary>
        Open,

        /// <summary>Save the current level.</summary>
        Save,

        /// <summary>Save the current level under a new name.</summary>
        SaveAs,

        /// <summary>Save a screenshot of the level.</summary>
        Screenshot,

        /// <summary>Play the current level in Cut the Rope: DX.</summary>
        Playtest,

        /// <summary>Close the current level.</summary>
        Close,

        /// <summary>Undo the last edit.</summary>
        Undo,

        /// <summary>Redo the last undone edit.</summary>
        Redo,

        /// <summary>Select every object in the active layer.</summary>
        SelectAll,

        /// <summary>Copy the current object selection.</summary>
        Copy,

        /// <summary>Cut the current object selection.</summary>
        Cut,

        /// <summary>Paste copied objects at the canvas target.</summary>
        Paste,

        /// <summary>Zoom the canvas in.</summary>
        ZoomIn,

        /// <summary>Zoom the canvas out.</summary>
        ZoomOut,

        /// <summary>Fit the level to the viewport.</summary>
        ZoomFit,

        /// <summary>Delete the selected object.</summary>
        Delete,

        /// <summary>Toggle live animation preview.</summary>
        ToggleAnimationPreview,

        /// <summary>Leave the focused text input, keeping its value, and return focus to the canvas.</summary>
        LeaveTextInput,
    }

    /// <summary>
    /// Pure keyboard-shortcut resolution, split by routing phase so the two are mutually exclusive:
    /// <see cref="ResolveCommand"/> maps the command-modifier menu chords (handled globally at the TopLevel),
    /// and <see cref="ResolveLocal"/> maps the no-modifier, focus-gated editor keys (handled on the bubble
    /// path). Neither touches view state, so both are unit-testable without a UI.
    /// </summary>
    public static class EditorShortcuts
    {
        /// <summary>
        /// Resolves a command-modifier menu chord. Returns <see cref="EditorShortcut.None"/> for any key that
        /// does not carry <paramref name="commandModifier"/> (⌘ on macOS, Ctrl elsewhere), so Delete/Space and
        /// bare typing fall through. On non-macOS, Ctrl+Y is an additional redo binding.
        /// </summary>
        /// <param name="key">The key that was pressed.</param>
        /// <param name="modifiers">The modifiers held with it.</param>
        /// <param name="commandModifier">The platform's command modifier: Meta on macOS, Control elsewhere.</param>
        /// <param name="isMacOS">Whether the host is macOS, which drops the Ctrl+Y redo binding.</param>
        /// <param name="dialogOpen">
        /// Whether a modal dialog is up. These chords are handled at the TopLevel in the tunnel phase, so
        /// without this guard they fire straight past the dialog: Ctrl+W would close the level behind it,
        /// and Ctrl+C/V/A would be swallowed before the dialog's own text fields ever saw them.
        /// </param>
        /// <param name="textInputFocused">
        /// Whether a text input has keyboard focus. The text-editing chords (select all, copy, cut, paste,
        /// undo, redo) then belong to the field, so they resolve to <see cref="EditorShortcut.None"/>;
        /// the remaining chords (save, open, zoom, ...) still work while typing.
        /// </param>
        public static EditorShortcut ResolveCommand(
            Key key, KeyModifiers modifiers, KeyModifiers commandModifier, bool isMacOS, bool dialogOpen, bool textInputFocused)
        {
            if (dialogOpen || !modifiers.HasFlag(commandModifier))
            {
                return EditorShortcut.None;
            }

            if (textInputFocused && IsTextEditingKey(key))
            {
                return EditorShortcut.None;
            }

            bool shift = modifiers.HasFlag(KeyModifiers.Shift);
#pragma warning disable IDE0072
            return key switch
            {
                Key.N when !shift => EditorShortcut.New,
                Key.O when !shift => EditorShortcut.Open,
                Key.S when !shift => EditorShortcut.Save,
                Key.S when shift => EditorShortcut.SaveAs,
                Key.P when shift => EditorShortcut.Screenshot,
                Key.P when !shift => EditorShortcut.Playtest,
                Key.W when !shift => EditorShortcut.Close,
                Key.Z when !shift => EditorShortcut.Undo,
                Key.Z when shift => EditorShortcut.Redo,
                Key.Y when !isMacOS => EditorShortcut.Redo,
                Key.A when !shift => EditorShortcut.SelectAll,
                Key.C when !shift => EditorShortcut.Copy,
                Key.X when !shift => EditorShortcut.Cut,
                Key.V when !shift => EditorShortcut.Paste,
                Key.OemPlus or Key.Add => EditorShortcut.ZoomIn,
                Key.OemMinus or Key.Subtract => EditorShortcut.ZoomOut,
                Key.D0 or Key.NumPad0 => EditorShortcut.ZoomFit,
                _ => EditorShortcut.None,
            };
#pragma warning restore IDE0072
        }

        /// <summary>
        /// Resolves a no-modifier editor key. Delete maps to <see cref="EditorShortcut.Delete"/> and Space toggles
        /// animation preview, both only when no text input is focused (so they still edit the field's text and
        /// Space activates focused controls). Enter without modifiers maps to <see cref="EditorShortcut.LeaveTextInput"/>
        /// only when a text input is focused; Shift+Enter is left to the field as a new line. Returns <see cref="EditorShortcut.None"/> for command-modifier chords.
        /// </summary>
        public static EditorShortcut ResolveLocal(Key key, KeyModifiers modifiers, bool textInputFocused)
        {
#pragma warning disable IDE0072
            return key switch
            {
                Key.Delete when !textInputFocused => EditorShortcut.Delete,
                Key.Space when modifiers == KeyModifiers.None && !textInputFocused => EditorShortcut.ToggleAnimationPreview,
                Key.Enter when modifiers == KeyModifiers.None && textInputFocused => EditorShortcut.LeaveTextInput,
                _ => EditorShortcut.None,
            };
#pragma warning restore IDE0072
        }

        private static bool IsTextEditingKey(Key key)
        {
            return key is Key.A or Key.C or Key.X or Key.V or Key.Z or Key.Y;
        }
    }
}
