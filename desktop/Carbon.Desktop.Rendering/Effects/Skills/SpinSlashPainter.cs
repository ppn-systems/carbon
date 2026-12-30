// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects.Sheets;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>The spin slash: two crescents turning outwards and the grit they throw.</summary>
internal static class SpinSlashPainter
{
    private const float StartRadius = 32f;
    private const float EndRadius = 90f;
    private const float Turn = MathF.PI * 3f;
    private const int Grit = 6;

    /// <summary>The colour of the motes that gather before this skill.</summary>
    public static readonly ColorRgba Mote = new(250, 204, 21);

    /// <summary>Paints two crescents, half a turn apart, that spin outwards.</summary>
    public static void Paint(ref PixelSurface surface, in CastFrame frame)
    {
        float t = Math.Clamp(frame.Seconds / frame.Duration, 0f, 1f);
        float eased = 1f - ((1f - t) * (1f - t) * (1f - t));
        float radius = float.Lerp(StartRadius, EndRadius, eased);
        float head = eased * Turn;
        float sweep = -float.Lerp(2.1f, 1.2f, eased);
        Vector2 centre = frame.Origin + new Vector2(0f, -6f);
        ColorRgba middle = Mote;
        Span<ColorRgba> inks = [new ColorRgba(180, 83, 9), middle, surface.IsLow ? middle : new ColorRgba(255, 255, 255)];

        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        float reach = radius + 10f;
        PixelShapes shapes = new(grid, surface.Cell, centre, new Vector2(reach, reach), radius > 46f ? 2 : 1);
        float block = shapes.Block;
        for (int blade = 0; blade < 2; blade++)
        {
            float from = head + (blade * MathF.PI);
            shapes.Arc(centre, radius, from, sweep, 17f, block, 1);
            shapes.Arc(centre, radius - (block * 0.5f), from, sweep * 0.8f, 12f, block, 2);
            shapes.Arc(centre, radius - (block * 0.5f), from, sweep * 0.5f, 6f, block, 3);
        }

        int grit = surface.IsLow ? Grit / 2 : Grit;
        for (int i = 0; i < grit; i++)
        {
            float angle = head - 0.4f + (i * MathF.Tau / grit) + (PixelShapes.Noise(7u, i) * 0.6f);
            float distance = radius + 2f + (PixelShapes.Noise(11u, i + frame.Step) * 6f);
            shapes.Square(centre + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance), (i & 1) == 0 ? 3f : 1.5f, (byte)((i % 2) + 1));
        }

        shapes.Flush(ref surface, inks, frame.Opacity);
    }
}
