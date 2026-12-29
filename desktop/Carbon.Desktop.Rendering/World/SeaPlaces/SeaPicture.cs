// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Desktop.Rendering.World.SeaPlaces;

/// <summary>A finished picture as rows of runs, from the top down. Made once and drawn without allocation.</summary>
internal sealed class SeaPicture
{
    private readonly SeaRun[] _runs;

    private SeaPicture(SeaRun[] runs, int anchorX, int anchorY, int width, int height)
    {
        _runs = runs;
        this.AnchorX = anchorX;
        this.AnchorY = anchorY;
        this.Width = width;
        this.Height = height;
    }

    public int AnchorX { get; }

    public int AnchorY { get; }

    public int Width { get; }

    public int Height { get; }

    public ReadOnlySpan<SeaRun> Runs => _runs;

    public static SeaPicture Of(ReadOnlySpan<SeaInk> inks, ReadOnlySpan<SeaSit> sits, int width, int anchorX, int anchorY)
    {
        List<SeaRun> runs = [];
        int height = inks.Length / width;
        for (int y = 0; y < height; y++)
        {
            int row = y * width;
            int x = 0;
            while (x < width)
            {
                SeaInk ink = inks[row + x];
                SeaSit sit = sits[row + x];
                int end = x + 1;
                while (end < width && inks[row + end] == ink && sits[row + end] == sit)
                {
                    end++;
                }

                if (ink != SeaInk.None)
                {
                    runs.Add(new SeaRun((short)x, (short)y, (short)(end - x), ink, sit));
                }

                x = end;
            }
        }

        return new SeaPicture([.. runs], anchorX, anchorY, width, height);
    }
}
