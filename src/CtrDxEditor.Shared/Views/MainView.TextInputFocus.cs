using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace CtrDxEditor.Views
{
    // Returns keyboard focus to the canvas when a press lands somewhere that cannot take focus itself, so a
    // click on "nothing" leaves the text field and editor shortcuts work again. The decision is pure (see
    // TextInputFocusPolicy); this file only gathers its inputs from the visual tree.
    public partial class MainView
    {
        // Bubble phase with handledEventsToo, at the TopLevel: it runs after Avalonia's own focus-on-press and
        // after any control that handled the press, so "a text input still has focus" means nothing else took it.
        // The TopLevel differs per attach, so this pairs with UnregisterTextInputFocusReturn.
        private void RegisterTextInputFocusReturn()
        {
            TopLevel.GetTopLevel(this)?.AddHandler(
                PointerPressedEvent, OnTopLevelPointerPressed, RoutingStrategies.Bubble, handledEventsToo: true);
        }

        private void UnregisterTextInputFocusReturn()
        {
            TopLevel.GetTopLevel(this)?.RemoveHandler(PointerPressedEvent, OnTopLevelPointerPressed);
        }

        private void OnTopLevelPointerPressed(object? sender, PointerPressedEventArgs e)
        {
            object? focusedElement = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();

            bool shouldReturnFocus = TextInputFocusPolicy.ShouldReturnFocusToCanvas(
                textInputFocused: IsTextInputFocused(focusedElement),
                pressedInsideTextInput: IsTextInputFocused(e.Source),
                pressedInsideKeepFocusControl: IsKeepFocusPress(e.Source, focusedElement),
                dialogOpen: IsDialogOpen,
                isPrimaryPress: e.GetCurrentPoint(null).Properties.IsLeftButtonPressed);

            if (shouldReturnFocus)
            {
                _ = _canvas.Focus();
            }
        }

        // Scroll bars and a numeric box's own spinner buttons are not focusable, yet using them is part of
        // working with the field, not leaving it. Another field's spinner does not count: it changes a different
        // value, so the focused field should let go.
        private static bool IsKeepFocusPress(object? pressSource, object? focusedElement)
        {
            return pressSource is Visual pressedVisual
                && (pressedVisual.FindAncestorOfType<ScrollBar>(includeSelf: true) is not null
                    || IsOwnSpinnerPress(pressedVisual, focusedElement));
        }

        private static bool IsOwnSpinnerPress(Visual pressedVisual, object? focusedElement)
        {
            return pressedVisual.FindAncestorOfType<NumericUpDown>(includeSelf: true) is { } pressedSpinner
                && focusedElement is Visual focusedVisual
                && focusedVisual.FindAncestorOfType<NumericUpDown>(includeSelf: true) == pressedSpinner;
        }
    }
}
