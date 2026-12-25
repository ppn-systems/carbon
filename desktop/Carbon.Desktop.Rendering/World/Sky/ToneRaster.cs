// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>
/// A scratch picture of tones, one byte a cell, that a shape is painted into once and then read back as rectangles,
/// so what overlaps in the shape is drawn once. Painted as a canvas, the red channel of a colour is the tone.
/// </summary>
internal sealed class ToneRaster : ICellCanvas
{
    private readonly List<int> _open = [];
    private readonly List<int> _next = [];
    private byte[] _tones = [];

    public int Width { get; private set; }

    public int Height { get; private set; }

    /// <summary>Returns the colour that paints <paramref name="tone"/> on a raster.</summary>
    public static ColorRgba Ink(byte tone) => new(tone, 0, 0);

    /// <summary>Empties the picture and sizes it.</summary>
    public void Clear(int width, int height)
    {
        (this.Width, this.Height) = (width, height);
        if (_tones.Length < width * height)
        {
            _tones = new byte[width * height];
        }

        Array.Clear(_tones, 0, width * height);
    }

    public byte At(int x, int y) => (uint)x < (uint)this.Width && (uint)y < (uint)this.Height ? _tones[(y * this.Width) + x] : (byte)0;

    public void Set(int x, int y, byte tone)
    {
        if ((uint)x < (uint)this.Width && (uint)y < (uint)this.Height)
        {
            _tones[(y * this.Width) + x] = tone;
        }
    }

    /// <inheritdoc/>
    public void Fill(int x, int y, int width, int height, ColorRgba color)
    {
        for (int row = y; row < y + height; row++)
        {
            for (int column = x; column < x + width; column++)
            {
                this.Set(column, row, color.R);
            }
        }
    }

    /// <summary>
    /// Adds the picture to <paramref name="runs"/>, shifted by (x, y): runs of one tone, joined downwards where the row
    /// below holds the same run.
    /// </summary>
    public void Extract(List<CellRun> runs, int x, int y)
    {
        ArgumentNullException.ThrowIfNull(runs);
        _open.Clear();
        for (int row = 0; row < this.Height; row++)
        {
            _next.Clear();
            int above = 0;
            int start = 0;
            for (int column = 1; column <= this.Width; column++)
            {
                byte tone = _tones[(row * this.Width) + start];
                if (column < this.Width && _tones[(row * this.Width) + column] == tone)
                {
                    continue;
                }

                if (tone != 0)
                {
                    int left = x + start;
                    while (above < _open.Count && runs[_open[above]].X < left)
                    {
                        above++;
                    }

                    CellRun run = new(left, y + row, column - start, 1, tone);
                    if (above < _open.Count && Continues(runs[_open[above]], in run))
                    {
                        runs[_open[above]] = runs[_open[above]] with { Height = runs[_open[above]].Height + 1 };
                        _next.Add(_open[above]);
                    }
                    else
                    {
                        _next.Add(runs.Count);
                        runs.Add(run);
                    }
                }

                start = column;
            }

            _open.Clear();
            _open.AddRange(_next);
        }
    }

    private static bool Continues(in CellRun above, in CellRun run) =>
        above.X == run.X && above.Width == run.Width && above.Tone == run.Tone && above.Y + above.Height == run.Y;
}
