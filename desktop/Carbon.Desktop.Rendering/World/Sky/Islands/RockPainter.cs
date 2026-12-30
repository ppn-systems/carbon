// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky.Islands;

/// <summary>Draws the rock under a chunk's rim in the colours of the hour.</summary>
internal sealed class RockPainter
{
    private const float DuskRed = 1.04f;
    private const float DuskGreen = 0.86f;
    private const float DuskBlue = 0.84f;

    private static readonly ColorRgba[] s_day =
    [
        RockColors.Outline, RockColors.Light, RockColors.Mid, RockColors.Shade,
        new(0x92, 0x80, 0x8E), new(0x6C, 0x5C, 0x7C), new(0x46, 0x3A, 0x64),
        new(0xA8, 0xD8, 0x60), new(0x5E, 0xA8, 0x52), new(0x2E, 0x66, 0x56),
        new(0xFF, 0xFF, 0xFF), new(0xDC, 0xEA, 0xF8), new(0x96, 0xA8, 0xD4),
        new(0xE4, 0xD4, 0xB4), new(0xBC, 0xA8, 0x94), new(0x7C, 0x6C, 0x7C),
        new(0xC4, 0xF4, 0xFF), new(0x5C, 0xB4, 0xE8),
    ];

    private readonly ColorRgba[] _colors = new ColorRgba[RockTone.Count];

    /// <summary>Takes the hour's colour: the low sun warms the rock; night is the light map's work.</summary>
    public void Tint(float hour, float night)
    {
        float warm = SkyTones.WarmthAt(hour) * (1f - night);
        for (int i = 0; i < _colors.Length; i++)
        {
            _colors[i] = ColorRgba.MixAllChannels(s_day[i], CellColors.Tint(s_day[i], DuskRed, DuskGreen, DuskBlue), warm);
        }
    }

    /// <summary>Gets the colour of each <see cref="RockTone"/>, tone n at n-1.</summary>
    public ReadOnlySpan<ColorRgba> Colors => _colors;

    public void Paint(ICellCanvas canvas, in SkyView view, ChunkSky sky)
    {
        ArgumentNullException.ThrowIfNull(sky);
        int left = view.CellOf(view.Bounds.X) - 2;
        int right = view.CellOf(view.Bounds.X + view.Bounds.Width) + 2;
        int top = view.CellOf(view.Bounds.Y) - 2;
        int bottom = view.CellOf(view.Bounds.Y + view.Bounds.Height) + 2;
        foreach (CellRun run in sky.Rock)
        {
            if (run.X < right && run.X + run.Width > left && run.Y < bottom && run.Y + run.Height > top)
            {
                canvas.Fill(run.X, run.Y, run.Width, run.Height, _colors[run.Tone - 1]);
            }
        }
    }
}
