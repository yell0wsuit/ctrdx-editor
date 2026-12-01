using Avalonia;

using CtrDxEditor.Core.Geometry;

namespace CtrDxEditor.Rendering
{
    /// <summary>
    /// The visible viewport: the part of the canvas not covered by floating chrome. The expanded layout floats
    /// its panels over the canvas, so the canvas draws under them, but fitting, centring, pan limits,
    /// scrollbars, badges and drop targets all work inside <see cref="VisibleViewport"/>.
    /// </summary>
    public sealed partial class LevelCanvas
    {
        /// <summary>Avalonia property backing <see cref="ViewportInsets"/>.</summary>
        public static readonly StyledProperty<Thickness> ViewportInsetsProperty =
            AvaloniaProperty.Register<LevelCanvas, Thickness>(nameof(ViewportInsets));

        /// <summary>Margins of the canvas covered by floating chrome; zero when nothing overlaps it.</summary>
        public Thickness ViewportInsets
        {
            get => GetValue(ViewportInsetsProperty);
            set => SetValue(ViewportInsetsProperty, value);
        }

        /// <summary>The part of the canvas not covered by floating chrome, in canvas coordinates.</summary>
        public Rect VisibleViewport => ViewportFor(Bounds.Size, ViewportInsets);

        /// <summary>
        /// The viewport for a canvas size and insets. Falls back to the whole canvas when the insets leave no
        /// room, so a window squeezed below the panels' width still navigates rather than collapsing to zero.
        /// </summary>
        /// <param name="size">The canvas size.</param>
        /// <param name="insets">The covered margins.</param>
        /// <returns>The visible rectangle in canvas coordinates.</returns>
        internal static Rect ViewportFor(Size size, Thickness insets)
        {
            double width = size.Width - insets.Left - insets.Right;
            double height = size.Height - insets.Top - insets.Bottom;
            return width > 0 && height > 0
                ? new Rect(insets.Left, insets.Top, width, height)
                : new Rect(size);
        }

        /// <summary>Re-expresses a canvas-space view in the coordinates of <paramref name="viewport"/>.</summary>
        private static ViewTransform ToViewport(ViewTransform view, Rect viewport)
        {
            return view with { PanX = view.PanX - viewport.X, PanY = view.PanY - viewport.Y };
        }

        /// <summary>Converts a view in <paramref name="viewport"/> coordinates back to canvas space.</summary>
        private static ViewTransform FromViewport(ViewTransform view, Rect viewport)
        {
            return view with { PanX = view.PanX + viewport.X, PanY = view.PanY + viewport.Y };
        }

        /// <summary>
        /// Keeps the level point at the centre of the old viewport at the centre of the new one, at the same
        /// zoom, after the canvas is resized or its insets change.
        /// </summary>
        private void ReframeViewport(Rect oldViewport, Rect newViewport)
        {
            if (Document is not { } doc
                || oldViewport.Width <= 0
                || oldViewport.Height <= 0
                || newViewport.Width <= 0
                || newViewport.Height <= 0)
            {
                return;
            }

            ViewTransform reframed = ViewNavigation.ResizeViewport(
                ToViewport(View, oldViewport),
                doc.Width,
                doc.Height,
                oldViewport.Width,
                oldViewport.Height,
                newViewport.Width,
                newViewport.Height);
            View = FromViewport(reframed, newViewport);
        }

        /// <summary>Reframes around the new insets, or runs a pending fit against them.</summary>
        private void HandleViewportInsetsChanged(AvaloniaPropertyChangedEventArgs change)
        {
            if (_pendingFit)
            {
                TryFit();
                return;
            }

            ReframeViewport(
                ViewportFor(Bounds.Size, change.GetOldValue<Thickness>()),
                ViewportFor(Bounds.Size, change.GetNewValue<Thickness>()));
            UpdateScrollState();
        }
    }
}
