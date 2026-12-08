namespace CtrDxEditor.Views
{
    /// <summary>
    /// Pure rule for when a pointer press should take keyboard focus out of a text input and hand it back to
    /// the canvas. Avalonia only moves focus to focusable controls, so a press on empty panel space, a label or
    /// a non-focusable button would otherwise leave the caret in the field and keep editor shortcuts blocked.
    /// </summary>
    public static class TextInputFocusPolicy
    {
        /// <summary>Decides whether a finished pointer press should return focus to the canvas.</summary>
        /// <param name="textInputFocused">Whether a text input still holds focus after the press was routed.</param>
        /// <param name="pressedInsideTextInput">Whether the press landed inside a text input (the same or another one).</param>
        /// <param name="pressedInsideKeepFocusControl">
        /// Whether the press landed on a control that works alongside the field without taking focus: a scroll
        /// bar, or the spinner buttons of the numeric box that owns the focused field.
        /// </param>
        /// <param name="dialogOpen">Whether a modal dialog is up; its fields keep focus, the canvas behind it is inert.</param>
        /// <param name="isPrimaryPress">Whether this is a primary press (left button, touch or pen contact).</param>
        public static bool ShouldReturnFocusToCanvas(
            bool textInputFocused,
            bool pressedInsideTextInput,
            bool pressedInsideKeepFocusControl,
            bool dialogOpen,
            bool isPrimaryPress)
        {
            bool pressCanLeaveField = textInputFocused && isPrimaryPress && !dialogOpen;
            return pressCanLeaveField && !pressedInsideTextInput && !pressedInsideKeepFocusControl;
        }
    }
}
