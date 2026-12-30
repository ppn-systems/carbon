// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects.Sheets;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>The arcane wave: arcs running out through a cone.</summary>
internal static class ArcaneWavePainter
{
    private const float HalfAngle = 0.58f;
    private const float StartRadius = 30f;
    private const float OuterRadius = 168f;
    private const float Apart = 0.06f;
    private const float Travel = 0.32f;
    private const int Arcs = 3;

    /// <summary>The colour of the motes that gather before this skill.</summary>
    public static readonly ColorRgba Mote = new(168, 85, 247);

    /// <summary>Paints three stepped arcs running out through the cone, one behind the other.</summary>
    public static void Paint(ref PixelSurface surface, in CastFrame frame)
    {
        Vector2 centre = frame.Origin + new Vector2(0f, -6f);
        ColorRgba middle = Mote;
        Span<ColorRgba> inks = [new ColorRgba(88, 28, 135), middle, surface.IsLow ? middle : new ColorRgba(245, 232, 255)];
        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        float time = frame.Timeline((Apart * (Arcs - 1)) + Travel);
        for (int i = 0; i < Arcs; i++)
        {
            float age = time - (i * Apart);
            if (age < 0f)
            {
                continue;
            }

            float t = Math.Clamp(age / Travel, 0f, 1f);
            float radius = float.Lerp(StartRadius, OuterRadius - (i * 12f), 1f - ((1f - t) * (1f - t)));
            // The arcs still to paint share what is left of the limit, so the last one is not starved.
            int share = (PixelSurface.MaxQuads - surface.Quads) / (Arcs - i);
            PaintArc(ref surface, grid, centre, frame.Angle, radius, inks, frame.Opacity * (1f - (i * 0.18f)), share);
        }
    }

    private static void PaintArc(
        ref PixelSurface surface,
        Span<byte> grid,
        Vector2 centre,
        float aim,
        float radius,
        ReadOnlySpan<ColorRgba> inks,
        float opacity,
        int limit)
    {
        // The box holds the arc only, not the whole circle it is part of.
        Vector2 middle = centre + (new Vector2(MathF.Cos(aim), MathF.Sin(aim)) * radius);
        Vector2 left = centre + (new Vector2(MathF.Cos(aim - HalfAngle), MathF.Sin(aim - HalfAngle)) * radius);
        Vector2 right = centre + (new Vector2(MathF.Cos(aim + HalfAngle), MathF.Sin(aim + HalfAngle)) * radius);
        Vector2 pad = new(12f, 12f);
        Vector2 low = Vector2.Min(middle, Vector2.Min(left, right)) - pad;
        Vector2 high = Vector2.Max(middle, Vector2.Max(left, right)) + pad;
        PixelShapes shapes = new(grid, surface.Cell, (low + high) * 0.5f, (high - low) * 0.5f, radius > 100f ? 3 : radius > 55f ? 2 : 1);
        float block = shapes.Block;
        float width = MathF.Max(block * 4f, 14f);
        for (int side = -1; side <= 1; side += 2)
        {
            float sweep = side * HalfAngle;
            shapes.Arc(centre, radius, aim, sweep, width, block, 1);
            shapes.Arc(centre, radius, aim, sweep * 0.86f, width - block, block, 2);
            shapes.Arc(centre, radius, aim, sweep * 0.6f, block * 1.5f, block, 3);
        }

        shapes.Flush(ref surface, inks, opacity, limit);
    }
}
