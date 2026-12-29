// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Desktop.Rendering.World.SeaPlaces;

/// <summary>
/// A finished picture as rows of runs, with the shape of its shadow: the core where the picture is and a soft rim about
/// it. Made once and drawn without allocation.
/// </summary>
internal sealed class SeaPicture
{
    // How far the soft rim of a shadow reaches beyond the picture, in cells.
    private const int Rim = 5;

    private readonly SeaRun[] _paint;
    private readonly SeaRun[] _core;
    private readonly SeaRun[] _rim;

    private SeaPicture(SeaRun[] paint, SeaRun[] core, SeaRun[] rim, int anchorX, int anchorY, int width, int height)
    {
        _paint = paint;
        _core = core;
        _rim = rim;
        this.AnchorX = anchorX;
        this.AnchorY = anchorY;
        this.Width = width;
        this.Height = height;
    }

    public int AnchorX { get; }

    public int AnchorY { get; }

    public int Width { get; }

    public int Height { get; }

    public ReadOnlySpan<SeaRun> Paint => _paint;

    public ReadOnlySpan<SeaRun> Core => _core;

    public ReadOnlySpan<SeaRun> Soft => _rim;

    public static SeaPicture Of(SeaSketch sketch, bool mirrored, int anchorX, int anchorY)
    {
        ArgumentNullException.ThrowIfNull(sketch);
        int width = sketch.Width;
        int height = sketch.Height;
        SeaInk[] cells = sketch.Cells(mirrored);

        // The shadow is the shape alone: no outline breaks it, and its rim is what lies near the shape and not in it.
        SeaInk[] core = new SeaInk[cells.Length];
        SeaInk[] rim = new SeaInk[cells.Length];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (cells[(y * width) + x] != SeaInk.None)
                {
                    core[(y * width) + x] = SeaInk.Shade;
                }
                else if (IsNear(cells, width, height, x, y))
                {
                    rim[(y * width) + x] = SeaInk.Shade;
                }
            }
        }

        return new SeaPicture(
            Runs(cells, width, height), Runs(core, width, height), Runs(rim, width, height),
            mirrored ? width - 1 - anchorX : anchorX, anchorY, width, height);
    }

    private static bool IsNear(SeaInk[] cells, int width, int height, int x, int y)
    {
        for (int dy = -Rim; dy <= Rim; dy++)
        {
            for (int dx = -Rim; dx <= Rim; dx++)
            {
                if ((dx * dx) + (dy * dy) <= Rim * Rim && (uint)(x + dx) < (uint)width && (uint)(y + dy) < (uint)height &&
                    cells[((y + dy) * width) + x + dx] != SeaInk.None)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static SeaRun[] Runs(SeaInk[] cells, int width, int height)
    {
        List<SeaRun> runs = [];
        for (int y = 0; y < height; y++)
        {
            int x = 0;
            while (x < width)
            {
                SeaInk ink = cells[(y * width) + x];
                int end = x + 1;
                while (end < width && cells[(y * width) + end] == ink)
                {
                    end++;
                }

                if (ink != SeaInk.None)
                {
                    runs.Add(new SeaRun((short)x, (short)y, (short)(end - x), ink));
                }

                x = end;
            }
        }

        return [.. runs];
    }
}
