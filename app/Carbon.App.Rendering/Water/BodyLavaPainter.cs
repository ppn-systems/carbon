// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.Water;

/// <summary>
/// Paints what a body standing in lava makes of it, in whole art pixels: a bright line where the surface meets it, slow
/// thick rings, and small flames and sparks where water would have foam. A pure function of time and seed;
/// allocation-free.
/// </summary>
internal static class BodyLavaPainter
{
    /// <summary>How slowly the lava takes a body's rings, against water.</summary>
    public const float RingPace = 0.45f;

    private const int Flames = 4;
    private const int Sparks = 5;
    private const float SparkSeconds = 1.3f;

    private static readonly ColorRgba s_bright = new(0xFF, 0xE8, 0x7A, 255);
    private static readonly ColorRgba s_melt = new(0xFF, 0x96, 0x20, 255);
    private static readonly ColorRgba s_deep = new(0xD8, 0x3C, 0x0A, 255);

    /// <summary>Paints the bright line at the height <paramref name="height"/>, two cells thick.</summary>
    public static void Line(GeometryBatch batch, in WaterLine line, float height)
    {
        float px = PixelGround.Pixel(batch);
        int row = (int)MathF.Floor(height / px);
        PixelGround.Block(batch, px, line.From + 1, row, line.To - line.From - 2, 1, s_bright);
        PixelGround.Block(batch, px, line.From, row + 1, line.To - line.From, 1, s_melt);
        PixelGround.Block(batch, px, line.From + 2, row + 2, Math.Max(0, line.To - line.From - 4), 1, s_deep);
    }

    /// <summary>Paints the far or the near arcs of the thick rings around a body.</summary>
    public static void Rings(GeometryBatch batch, Vector2 foot, float halfWidth, ReadOnlySpan<BodyRing> rings, bool near)
    {
        float px = PixelGround.Pixel(batch);
        for (int i = 0; i < rings.Length; i++)
        {
            Vector2 radii = BodyRings.Radii(halfWidth, rings[i].Spread);
            byte alpha = (byte)(255f * MathF.Min(1f, rings[i].Alpha * 1.4f));
            for (int arc = near ? 0 : BodyRings.Arcs / 2; arc < (near ? BodyRings.Arcs / 2 : BodyRings.Arcs); arc++)
            {
                (float from, float sweep) = BodyRings.Arc(arc);
                PixelGround.Arc(batch, foot, radii.X, radii.Y, from, sweep, s_melt with { A = alpha });
                PixelGround.Arc(batch, foot + new Vector2(0f, px), radii.X, radii.Y, from, sweep, s_deep with { A = alpha });
            }
        }
    }

    /// <summary>
    /// Paints the small flames along the line, which flicker, and the sparks that rise from it. When
    /// <paramref name="still"/> the flames stand and nothing rises.
    /// </summary>
    public static void Fire(GeometryBatch batch, in WaterLine line, float height, float time, uint seed, bool still)
    {
        float px = PixelGround.Pixel(batch);
        int row = (int)MathF.Floor(height / px);
        int span = Math.Max(1, line.To - line.From);
        for (int i = 0; i < Flames; i++)
        {
            int column = line.From + (((i * span) + (int)(seed % 3)) / Flames);
            int tall = still ? 2 : 1 + (int)(1.5f * (1f + MathF.Sin((time * 7f) + (i * 2.4f) + (seed % 11))));
            PixelGround.Block(batch, px, column, row - tall, 2, tall, s_melt);
            PixelGround.Block(batch, px, column, row - tall - 1, 1, 1, s_bright);
        }

        if (still)
        {
            return;
        }

        for (int i = 0; i < Sparks; i++)
        {
            float turn = (time / SparkSeconds) + (i / (float)Sparks) + (seed % 13 * 0.07f);
            float age = turn - MathF.Floor(turn);
            int column = line.From + ((int)((i * 5) + (seed % 7) + (MathF.Floor(turn) * 3f)) % span);
            column += (int)MathF.Round(MathF.Sin((age * 5f) + i) * 2f);
            ColorRgba spark = age < 0.5f ? s_bright : s_melt;
            PixelGround.Block(batch, px, column, row - (int)(age * 22f), 1, 1, spark with { A = (byte)(255f * (1f - age)) });
        }
    }
}
