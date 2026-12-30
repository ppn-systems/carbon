// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Cells;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The ordered dither of the cell painters.</summary>
public sealed class CellDitherTests
{
    [Fact]
    public void Dither_LeftOfAndAboveCellZero_RepeatsEveryFourCells()
    {
        // Sixteen coverages, one between each two thresholds, tell every entry of the order apart.
        for (int level = 0; level < 16; level++)
        {
            float coverage = (level + 0.5f) / 16f;
            for (int y = -8; y <= 8; y++)
            {
                for (int x = -8; x <= 8; x++)
                {
                    CellCanvasShapes.Dither(x, y, coverage).Should().Be(
                        CellCanvasShapes.Dither(x + 4, y + 4, coverage), "cell ({0}, {1}) is four before the one compared", x, y);
                }
            }
        }
    }
}
