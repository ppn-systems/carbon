// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>The volley: a fan of three arrows.</summary>
internal static class VolleyPainter
{
    private const float Spread = MathF.PI / 15f;

    /// <summary>The colour of the motes that gather before this skill.</summary>
    public static readonly ColorRgba Mote = new(253, 224, 71);

    /// <summary>Paints three small arrows fanning out, each with a short tail.</summary>
    public static void Paint(ref PixelSurface surface, in CastFrame frame)
    {
        ColorRgba shaft = new(180, 83, 9);
        Span<ColorRgba> inks = [new ColorRgba(31, 19, 8), shaft, surface.IsLow ? shaft : new ColorRgba(241, 245, 249), Mote.WithAlpha(170)];
        float travel = 26f + (72f * Math.Clamp(frame.Seconds / frame.Duration, 0f, 1f));
        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        for (int i = -1; i <= 1; i++)
        {
            float angle = frame.Angle + (i * Spread);
            Vector2 way = new(MathF.Cos(angle), MathF.Sin(angle));
            Vector2 tip = frame.Origin + new Vector2(0f, -7f) + (way * travel);
            PixelShapes shapes = new(grid, surface.Cell, tip - (way * 9f), new Vector2(18f, 18f));
            float block = shapes.Block;
            Vector2 side = new(-way.Y, way.X);
            shapes.Line(tip - (way * (block * 12f)), tip - (way * (block * 9f)), block, block, 4);
            shapes.Line(tip - (way * (block * 8f)), tip - (way * (block * 3f)), block, block, 2);
            shapes.Triangle(tip + way, tip - (way * (block * 3f)) + (side * (block * 2f)), tip - (way * (block * 3f)) - (side * (block * 2f)), 3);
            shapes.Outline(1);
            shapes.Flush(ref surface, inks, frame.Opacity);
        }
    }
}
