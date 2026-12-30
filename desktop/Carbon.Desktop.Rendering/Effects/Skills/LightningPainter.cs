// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects.Sheets;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>The lightning strike: a jagged bolt and the forks at its foot.</summary>
internal static class LightningPainter
{
    // Drawn length of a cast that names no impact point (a showcase).
    private const float BoltLength = 168f;
    private const float Step = 32f;
    private const int Redraws = 3;
    private const int Forks = 4;

    // Rectangles kept for the forks when the bolt is flushed.
    private const int ForkQuads = 28;

    /// <summary>The colour of the motes that gather before this skill.</summary>
    public static readonly ColorRgba Mote = new(196, 181, 253);

    /// <summary>Paints a jagged bolt across the cast, redrawn a few times, and the forks it leaves on the ground.</summary>
    public static void Paint(ref PixelSurface surface, in CastFrame frame)
    {
        float length = frame.ImpactDistance > 0f ? frame.ImpactDistance : BoltLength;
        Vector2 from = frame.Origin + new Vector2(0f, -8f) + (frame.Aim * MathF.Min(14f, length * 0.25f));
        Vector2 to = frame.Origin + (frame.Aim * length);
        ColorRgba middle = Mote;
        Span<ColorRgba> inks = [new ColorRgba(124, 58, 237), middle, surface.IsLow ? middle : new ColorRgba(255, 255, 255)];
        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        uint seed = 41u + (uint)frame.Step;

        if (frame.Step <= Redraws)
        {
            Vector2 centre = (from + to) * 0.5f;
            Vector2 half = (Vector2.Abs(to - from) * 0.5f) + new Vector2(24f, 24f);
            PixelShapes bolt = new(grid, surface.Cell, centre, half, minCells: 2);
            bolt.Bolt(from, to, Step, 12f, seed, bolt.Block * 2f, 2);
            bolt.Bolt(from, to, Step, 12f, seed, bolt.Block, 3);
            bolt.Shade(1);
            bolt.Flush(ref surface, inks, frame.Opacity, PixelSurface.MaxQuads - surface.Quads - ForkQuads);
        }

        PixelShapes forks = new(grid, surface.Cell, to, new Vector2(34f, 30f), minCells: 2);
        float grow = Math.Clamp(0.55f + (frame.Step * 0.2f), 0f, 1f);
        for (int i = 0; i < Forks; i++)
        {
            float angle = frame.Angle + (((i & 1) == 0 ? 0.75f : 2.3f) * (i < 2 ? 1f : -1f));
            Vector2 way = new(MathF.Cos(angle), MathF.Sin(angle) * 0.55f);
            forks.Bolt(to, to + (way * (30f * grow)), 10f, 4f, seed + (uint)i, forks.Block, 2);
        }

        forks.Square(to, frame.Step <= Redraws ? 9f : 4.5f, 2);
        forks.Square(to, frame.Step <= Redraws ? 4.5f : forks.Block, 3);
        forks.Shade(1);
        forks.Flush(ref surface, inks, frame.Opacity);
    }
}
