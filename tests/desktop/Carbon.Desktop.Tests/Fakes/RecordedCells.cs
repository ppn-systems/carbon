// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>A canvas that keeps which cells were painted and in what colour, the last paint of a cell winning.</summary>
internal sealed class RecordedCells : ICellCanvas
{
    public Dictionary<(int X, int Y), ColorRgba> Cells { get; } = [];

    public void Fill(int x, int y, int width, int height, ColorRgba color)
    {
        for (int row = y; row < y + height; row++)
        {
            for (int column = x; column < x + width; column++)
            {
                this.Cells[(column, row)] = color;
            }
        }
    }
}
