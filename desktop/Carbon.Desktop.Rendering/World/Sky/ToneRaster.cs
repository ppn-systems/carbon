// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky.Islands;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>
/// A scratch picture of tones, one byte a cell, that a shape is painted into once and then read back as rectangles,
/// so what the shape paints over itself is drawn once. Painted as a canvas, the red channel of a colour is the tone.
/// </summary>
internal sealed class ToneRaster : ICellCanvas
{
    private byte[] _tones = [];
    private bool[] _covered = [];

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
    /// Adds the picture to <paramref name="runs"/>, shifted by (x, y), as few rectangles of one tone as a greedy cover
    /// finds. No two overlap, so nothing is painted twice.
    /// </summary>
    public void Extract(List<CellRun> runs, int x, int y)
    {
        ArgumentNullException.ThrowIfNull(runs);
        if (_covered.Length < _tones.Length)
        {
            _covered = new bool[_tones.Length];
        }

        Array.Clear(_covered, 0, this.Width * this.Height);
        for (int row = 0; row < this.Height; row++)
        {
            for (int column = 0; column < this.Width; column++)
            {
                int at = (row * this.Width) + column;
                if (_covered[at] || _tones[at] == 0)
                {
                    continue;
                }

                (int width, int height) = this.Largest(column, row, _tones[at]);
                for (int down = 0; down < height; down++)
                {
                    Array.Fill(_covered, true, ((row + down) * this.Width) + column, width);
                }

                runs.Add(new CellRun(x + column, y + row, width, height, _tones[at]));
            }
        }
    }

    // The largest rectangle of one tone whose upper left cell is (x, y), trying every height.
    private (int Width, int Height) Largest(int x, int y, byte tone)
    {
        int reach = this.Width - x;
        (int Width, int Height) best = (1, 1);
        for (int height = 1; y + height <= this.Height; height++)
        {
            int width = 0;
            while (width < reach && !_covered[((y + height - 1) * this.Width) + x + width] && _tones[((y + height - 1) * this.Width) + x + width] == tone)
            {
                width++;
            }

            if (width == 0)
            {
                break;
            }

            reach = width;
            if (width * height > best.Width * best.Height)
            {
                best = (width, height);
            }
        }

        return best;
    }
}
