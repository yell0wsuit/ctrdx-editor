using System;
using System.IO;

using CtrDxEditor.Views;

using Xunit;

namespace CtrDxEditor.Tests
{
    /// <summary>Tests when a pointer press takes focus out of a text input and returns it to the canvas.</summary>
    public class TextInputFocusPolicyTests
    {
        /// <summary>A primary press on empty space while a field has focus hands focus back to the canvas.</summary>
        [Fact]
        public void PressOnEmptySpaceReturnsFocusToCanvas()
        {
            Assert.True(TextInputFocusPolicy.ShouldReturnFocusToCanvas(
                textInputFocused: true,
                pressedInsideTextInput: false,
                pressedInsideKeepFocusControl: false,
                dialogOpen: false,
                isPrimaryPress: true));
        }

        /// <summary>With no field focused there is nothing to leave, so focus is not touched.</summary>
        [Fact]
        public void NoFocusedTextInputLeavesFocusAlone()
        {
            Assert.False(TextInputFocusPolicy.ShouldReturnFocusToCanvas(
                textInputFocused: false,
                pressedInsideTextInput: false,
                pressedInsideKeepFocusControl: false,
                dialogOpen: false,
                isPrimaryPress: true));
        }

        /// <summary>A press inside a text input (moving the caret, or switching fields) keeps text focus.</summary>
        [Fact]
        public void PressInsideTextInputKeepsFocus()
        {
            Assert.False(TextInputFocusPolicy.ShouldReturnFocusToCanvas(
                textInputFocused: true,
                pressedInsideTextInput: true,
                pressedInsideKeepFocusControl: false,
                dialogOpen: false,
                isPrimaryPress: true));
        }

        /// <summary>Scrolling the panel or using the field's own spinner is part of editing, not leaving.</summary>
        [Fact]
        public void PressOnKeepFocusControlKeepsFocus()
        {
            Assert.False(TextInputFocusPolicy.ShouldReturnFocusToCanvas(
                textInputFocused: true,
                pressedInsideTextInput: false,
                pressedInsideKeepFocusControl: true,
                dialogOpen: false,
                isPrimaryPress: true));
        }

        /// <summary>A dialog's fields keep focus: the canvas behind a modal dialog must not take it.</summary>
        [Fact]
        public void OpenDialogKeepsFocus()
        {
            Assert.False(TextInputFocusPolicy.ShouldReturnFocusToCanvas(
                textInputFocused: true,
                pressedInsideTextInput: false,
                pressedInsideKeepFocusControl: false,
                dialogOpen: true,
                isPrimaryPress: true));
        }

        /// <summary>Right and middle presses (context menu, canvas pan) do not move focus, matching Avalonia.</summary>
        [Fact]
        public void NonPrimaryPressKeepsFocus()
        {
            Assert.False(TextInputFocusPolicy.ShouldReturnFocusToCanvas(
                textInputFocused: true,
                pressedInsideTextInput: false,
                pressedInsideKeepFocusControl: false,
                dialogOpen: false,
                isPrimaryPress: false));
        }

        /// <summary>The handler runs at the TopLevel after everything else and is removed on detach.</summary>
        [Fact]
        public void FocusReturnIsWiredAtTopLevelBubble()
        {
            string source = File.ReadAllText(SourcePath("CtrDxEditor.Shared", "Views", "MainView.TextInputFocus.cs"));
            string view = File.ReadAllText(SourcePath("CtrDxEditor.Shared", "Views", "MainView.axaml.cs"));

            Assert.Contains(
                "PointerPressedEvent, OnTopLevelPointerPressed, RoutingStrategies.Bubble, handledEventsToo: true",
                source, StringComparison.Ordinal);
            Assert.Contains("RemoveHandler(PointerPressedEvent, OnTopLevelPointerPressed)", source, StringComparison.Ordinal);
            Assert.Contains("RegisterTextInputFocusReturn();", view, StringComparison.Ordinal);
            Assert.Contains("UnregisterTextInputFocusReturn();", view, StringComparison.Ordinal);
        }

        private static string SourcePath(params string[] parts)
        {
            string path = AppContext.BaseDirectory;
            while (Path.GetFileName(path) != "src")
            {
                path = Directory.GetParent(path)?.FullName
                       ?? throw new InvalidOperationException("Could not locate src directory.");
            }

            return Path.Combine([path, .. parts]);
        }
    }
}
