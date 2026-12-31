// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky.Clouds;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky.Motes;

/// <summary>Draws a chunk's waterfalls: the sheet with its foam at the lip, the spray at its foot and, by day, a bow.</summary>
internal sealed class FallPainter
{
    private readonly ColorRgba[] _colors = new ColorRgba[4];

    public void Paint(ICellCanvas canvas, in SkyView view, ChunkSky sky, in CloudTones cloud)
    {
        ArgumentNullException.ThrowIfNull(sky);
        int left = view.CellOf(view.Bounds.X);
        int right = view.CellOf(view.Bounds.X + view.Bounds.Width) + 1;
        int top = view.CellOf(view.Bounds.Y) - FallShape.Length - 30;
        int bottom = view.CellOf(view.Bounds.Y + view.Bounds.Height) + 2;
        this.Tint(view.Night);
        foreach (Fall fall in sky.Falls)
        {
            FallColumn first = sky.FallColumns[fall.First];
            FallColumn last = sky.FallColumns[fall.First + fall.Count - 1];
            // The spray and the bow stand well past the sheet: they stay while any of them shows.
            int reach = Math.Max(SprayPainter.Reach(fall.Count), MistBowPainter.Reach(fall.Count));
            if (first.X - reach > right || last.X + reach < left || Math.Min(first.Lip, last.Lip) > bottom || Math.Max(first.Lip, last.Lip) < top)
            {
                continue;
            }

            for (int i = 0; i < fall.Count; i++)
            {
                FallColumn column = sky.FallColumns[fall.First + i];
                if (column.X >= left && column.X <= right)
                {
                    this.Column(canvas, in view, column, i, fall.Count);
                }
            }

            int middle = (first.X + last.X) / 2;
            int foot = sky.FallColumns[fall.First + (fall.Count / 2)].Lip + FallShape.Length - 6;
            SprayPainter.Paint(canvas, in view, middle, foot, fall.Count, in cloud);
            MistBowPainter.Paint(canvas, in view, middle, foot, fall.Count);
        }
    }

    private void Tint(float night)
    {
        // The light map darkens the night; the water only loses its glare.
        float dim = night * 0.25f;
        ColorRgba deep = new(0x3C, 0x8C, 0xC8);
        _colors[FallShape.Water - 1] = ColorRgba.MixAllChannels(new(0x5C, 0xB6, 0xE4, 0xF4), deep, dim);
        _colors[FallShape.Light - 1] = ColorRgba.MixAllChannels(new(0xA4, 0xE0, 0xF6, 0xF4), deep, dim);
        _colors[FallShape.Foam - 1] = ColorRgba.MixAllChannels(new(0xF4, 0xFD, 0xFF), deep, dim);
        _colors[FallShape.Deep - 1] = ColorRgba.MixAllChannels(new(0x44, 0x94, 0xD0, 0xF4), deep, dim);
    }

    // One column, a run of one tone at a time.
    private void Column(ICellCanvas canvas, in SkyView view, FallColumn column, int index, int count)
    {
        // The outer columns are the sheet's two sides: the west one catches the light, the east one is in shade.
        bool westSide = index < 2;
        bool eastSide = index >= count - 3;
        float time = view.Low ? 0f : view.Time;
        int length = view.Low ? FallShape.StrandsTo : FallShape.Length;
        int start = 0;
        byte tone = this.ToneAt(column.X, 0, time, view.Low, westSide, eastSide);
        for (int below = 1; below <= length; below++)
        {
            byte next = below < length ? this.ToneAt(column.X, below, time, view.Low, westSide, eastSide) : byte.MaxValue;
            if (next == tone)
            {
                continue;
            }

            if (tone != FallShape.None)
            {
                canvas.Fill(column.X, column.Lip + start, 1, below - start, _colors[tone - 1]);
            }

            (start, tone) = (below, next);
        }

        // The lip rolls over in a line of foam whose edge is uneven.
        int curl = 2 + CellHash.Range((column.X / 3) + (view.Low ? 0 : (int)(view.Time * 6f)), 605, 0, 2);
        canvas.Fill(column.X, column.Lip - 2, 1, curl + 1, _colors[FallShape.Foam - 1]);
        canvas.Dot(column.X, column.Lip + curl - 1, _colors[FallShape.Light - 1]);
    }

    private byte ToneAt(int column, int below, float time, bool closed, bool westSide, bool eastSide)
    {
        byte tone = closed && below >= FallShape.SheetTo
            ? FallShape.At(column, below % FallShape.SheetTo, time)
            : FallShape.At(column, below, time);
        if (tone == FallShape.None || below >= FallShape.StrandsTo)
        {
            return tone;
        }

        return westSide && tone == FallShape.Water ? FallShape.Light : eastSide && tone == FallShape.Water ? FallShape.Deep : tone;
    }
}
