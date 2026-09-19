using System;

namespace CtrDxEditor.Core.Editing
{
    /// <summary>Chooses how far apart to draw grid lines so a fine grid neither floods the frame nor fills solid.</summary>
    /// <remarks>
    /// Snapping always uses the exact grid size; only the drawn lines are thinned. A 1-unit grid on a
    /// 640-unit level would otherwise emit hundreds of lines per axis per frame.
    /// </remarks>
    public static class GridStride
    {
        /// <summary>Minimum on-screen gap between drawn grid lines, in pixels.</summary>
        public const double DefaultMinScreenPx = 6;

        /// <summary>Returns the level-unit spacing between drawn lines: the smallest multiple of the grid that is at least <paramref name="minScreenPx"/> apart on screen.</summary>
        /// <param name="gridSize">The snapping grid size in level units; values below 1 are treated as 1.</param>
        /// <param name="zoom">Screen pixels per level unit.</param>
        /// <param name="minScreenPx">Minimum on-screen spacing.</param>
        /// <returns>A positive multiple of the grid size.</returns>
        public static int Compute(int gridSize, double zoom, double minScreenPx = DefaultMinScreenPx)
        {
            int grid = Math.Max(1, gridSize);
            if (!(zoom > 0))
            {
                return grid;
            }
            double k = Math.Ceiling(minScreenPx / (grid * zoom));
            return k <= 1 ? grid : grid * (int)Math.Min(k, int.MaxValue / grid);
        }
    }
}
