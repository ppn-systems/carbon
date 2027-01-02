// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.App.Rendering.World.Ruins;

/// <summary>A finished picture as rows of runs, from the top down. Made once and drawn without allocation.</summary>
internal sealed class RuinPicture
{
    private readonly RuinRun[] _runs;

    private RuinPicture(RuinRun[] runs, int width, int height, int anchorX, int foot)
    {
        _runs = runs;
        this.Width = width;
        this.Height = height;
        this.AnchorX = anchorX;
        this.Foot = foot;
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>Gets the column that lies on the middle of the piece's footprint.</summary>
    public int AnchorX { get; }

    /// <summary>Gets the row that lies on the south edge of the piece's footprint.</summary>
    public int Foot { get; }

    public ReadOnlySpan<RuinRun> Runs => _runs;

    public static RuinPicture Of(ReadOnlySpan<RuinInk> inks, int width, int anchorX, int foot)
    {
        List<RuinRun> runs = [];
        int height = inks.Length / width;
        for (int y = 0; y < height; y++)
        {
            int x = 0;
            while (x < width)
            {
                RuinInk ink = inks[(y * width) + x];
                int end = x + 1;
                while (end < width && inks[(y * width) + end] == ink)
                {
                    end++;
                }

                if (ink != RuinInk.None)
                {
                    runs.Add(new RuinRun((short)x, (short)y, (short)(end - x), ink));
                }

                x = end;
            }
        }

        return new RuinPicture([.. runs], width, height, anchorX, foot);
    }
}
