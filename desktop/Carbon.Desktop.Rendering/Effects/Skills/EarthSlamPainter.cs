// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects.Sheets;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>The earth slam: cracks in the ground and hopping stones.</summary>
internal static class EarthSlamPainter
{
    private const float CrackSeconds = 0.12f;
    private const float HopSeconds = 0.3f;
    private const float HopHeight = 12f;
    private const float Squash = 0.62f;
    private const int Cracks = 6;
    private const int Stones = 10;

    // Rectangles kept for the stones when the cracks are flushed.
    private const int StoneQuads = 70;

    /// <summary>The colour of the motes that gather before this skill.</summary>
    public static readonly ColorRgba Mote = new(253, 186, 116);

    /// <summary>Paints cracks running out from the blow and the stones that hop out of them.</summary>
    public static void Paint(ref PixelSurface surface, in CastFrame frame)
    {
        Vector2 impact = frame.Origin + new Vector2(0f, 3f) + (frame.Aim * 18f);
        ColorRgba middle = new(180, 83, 9);
        ColorRgba light = Mote;
        Span<ColorRgba> inks = [new ColorRgba(92, 51, 16), middle, surface.IsLow ? middle : light];
        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];

        PixelShapes cracks = new(grid, surface.Cell, impact, new Vector2(52f, 38f));
        float grow = Math.Clamp(0.4f + (0.6f * (frame.Seconds / CrackSeconds)), 0f, 1f);
        for (int i = 0; i < Cracks; i++)
        {
            float angle = frame.Angle + 0.3f + (i * MathF.Tau / Cracks);
            Vector2 way = new(MathF.Cos(angle), MathF.Sin(angle) * Squash);
            float length = (34f + (12f * PixelShapes.Noise(23u, i))) * grow;
            cracks.Bolt(impact, impact + (way * length), 12f, 3.5f, 29u + (uint)i, cracks.Block, 2);
            cracks.Line(impact, impact + (way * (length * 0.18f)), cracks.Block, cracks.Block, 3);
        }

        cracks.Shade(1);
        cracks.Flush(ref surface, inks, frame.Opacity, PixelSurface.MaxQuads - surface.Quads - StoneQuads);

        PixelShapes stones = new(grid, surface.Cell, impact + new Vector2(0f, -6f), new Vector2(62f, 50f));
        float t = Math.Clamp(frame.Seconds / HopSeconds, 0f, 1f);
        int count = surface.IsLow ? Stones / 2 : Stones;
        for (int i = 0; i < count; i++)
        {
            float angle = (i * MathF.Tau / count) + (PixelShapes.Noise(31u, i) * 0.5f);
            float distance = 14f + ((20f + (22f * PixelShapes.Noise(37u, i))) * (0.35f + (0.65f * t)));
            Vector2 at = impact + (new Vector2(MathF.Cos(angle), MathF.Sin(angle) * Squash) * distance);
            at.Y -= MathF.Sin(t * MathF.PI) * HopHeight * (0.6f + (0.4f * PixelShapes.Noise(43u, i)));
            float size = (i % 3) == 0 ? 7.5f : 6f;
            stones.Square(at, size, 2);
            stones.Box(at - new Vector2(size * 0.17f, size * 0.25f), size * 0.66f, size * 0.5f, 3);
        }

        stones.Outline(1);
        stones.Flush(ref surface, inks, frame.Opacity);
    }
}
