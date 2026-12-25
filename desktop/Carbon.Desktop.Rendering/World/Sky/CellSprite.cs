// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>A shape of the sky found once and painted wherever it stands.</summary>
internal sealed class CellSprite(CellRun[] runs, int width, int height)
{
    private readonly CellRun[] _runs = runs;

    /// <summary>Gets the width in art pixels of the raster it was found on.</summary>
    public int Width { get; } = width;

    public int Height { get; } = height;

    public ReadOnlySpan<CellRun> Runs => _runs;

    /// <summary>
    /// Paints the sprite with its upper left corner at cell (x, y), each raster cell <paramref name="scale"/> art
    /// pixels wide, tone n in colour n-1 of <paramref name="colors"/>.
    /// </summary>
    public void Paint(ICellCanvas canvas, int x, int y, ReadOnlySpan<ColorRgba> colors, int scale = 1)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        foreach (CellRun run in _runs)
        {
            canvas.Fill(x + (run.X * scale), y + (run.Y * scale), run.Width * scale, run.Height * scale, colors[run.Tone - 1]);
        }
    }
}
