using CtrDxEditor.Core.Editing;

using Xunit;

namespace CtrDxEditor.Core.Tests
{
    /// <summary>Tests the drawn-grid thinning that keeps fine grids cheap and legible.</summary>
    public class GridStrideTests
    {
        /// <summary>A grid already coarse enough on screen is drawn at its own size.</summary>
        [Theory]
        [InlineData(32, 1.0, 32)]
        [InlineData(6, 1.0, 6)]
        [InlineData(8, 2.0, 8)]
        public void CoarseGridDrawsEveryLine(int grid, double zoom, int expected)
        {
            Assert.Equal(expected, GridStride.Compute(grid, zoom));
        }

        /// <summary>A grid too fine on screen is drawn every k-th line, the smallest k that clears the minimum.</summary>
        [Theory]
        [InlineData(1, 1.0, 6)]
        [InlineData(1, 0.5, 12)]
        [InlineData(32, 0.1, 64)]
        [InlineData(4, 1.0, 8)]
        public void FineGridIsThinnedToMultiple(int grid, double zoom, int expected)
        {
            Assert.Equal(expected, GridStride.Compute(grid, zoom));
        }

        /// <summary>Degenerate inputs never produce a zero or negative stride (which would hang the draw loop).</summary>
        [Theory]
        [InlineData(0, 1.0)]
        [InlineData(-3, 1.0)]
        [InlineData(16, 0.0)]
        [InlineData(16, double.NaN)]
        public void DegenerateInputsStayPositive(int grid, double zoom)
        {
            Assert.True(GridStride.Compute(grid, zoom) >= 1);
        }
    }
}
