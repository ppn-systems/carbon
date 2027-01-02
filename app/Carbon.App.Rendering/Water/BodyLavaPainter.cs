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

    private const int Flames = 3;
    private const int Sparks = 5;
    private const float SparkSeconds = 1.3f;
    private const float SwimMoving = 6f;
    private const int WakeCells = 8;
    private const int SplashDrops = 12;

    private static readonly ColorRgba s_bright = new(0xFF, 0xE8, 0x7A, 255);
    private static readonly ColorRgba s_melt = new(0xFF, 0x96, 0x20, 255);
    private static readonly ColorRgba s_deep = new(0xD8, 0x3C, 0x0A, 255);

    /// <summary>Paints the bright broken line at the height <paramref name="height"/>, one cell high.</summary>
    public static void Line(GeometryBatch batch, in WaterLine line, float height)
    {
        float px = PixelGround.Pixel(batch);
        int row = (int)MathF.Floor(height / px);
        for (int column = line.From; column < line.To; column++)
        {
            // Open in the wandering gap of a waterline, and in a cell of every five besides.
            if ((column >= line.Gap && column < line.GapEnd) || (column - line.From) % 5 == 3)
            {
                continue;
            }

            bool end = column < line.From + WaterLine.Beyond || column >= line.To - WaterLine.Beyond;
            PixelGround.Block(batch, px, column, row, 1, 1, end ? s_melt : s_bright);
        }
    }

    /// <summary>
    /// Paints the far or the near arcs of the thick rings around a body: those of <paramref name="open"/>, one bit each,
    /// so that none is drawn over the shore.
    /// </summary>
    public static void Rings(GeometryBatch batch, Vector2 foot, float halfWidth, ReadOnlySpan<BodyRing> rings, bool near, int open)
    {
        float px = PixelGround.Pixel(batch);
        for (int i = 0; i < rings.Length; i++)
        {
            Vector2 radii = BodyRings.Radii(halfWidth, rings[i].Spread);
            byte alpha = (byte)(255f * MathF.Min(1f, rings[i].Alpha * 1.4f));
            for (int arc = near ? 0 : BodyRings.Arcs / 2; arc < (near ? BodyRings.Arcs / 2 : BodyRings.Arcs); arc++)
            {
                if ((open & (1 << arc)) == 0)
                {
                    continue;
                }

                (float from, float sweep) = BodyRings.Arc(arc);
                PixelGround.Arc(batch, foot, radii.X, radii.Y, from, sweep, s_melt with { A = alpha });
                PixelGround.Arc(batch, foot + new Vector2(0f, px), radii.X, radii.Y, from, sweep, s_deep with { A = alpha });
            }
        }
    }

    /// <summary>
    /// Paints what a swimming beast makes of the lava: a bow wave before it and a short wake of broken bright cells behind
    /// when it moves, and the splash of its fall when <paramref name="splash"/>.
    /// </summary>
    public static void Swim(GeometryBatch batch, in WaterLine line, Vector2 foot, Vector2 velocity, float time, bool still, bool splash)
    {
        float px = PixelGround.Pixel(batch);
        int row = (int)MathF.Floor(foot.Y / px);
        if (velocity.LengthSquared() > SwimMoving * SwimMoving)
        {
            Vector2 ahead = Vector2.Normalize(velocity);
            Vector2 aside = new(-ahead.Y, ahead.X);
            float half = (line.To - line.From) * px * 0.5f;
            Vector2 middle = new((line.From + line.To) * px * 0.5f, foot.Y);
            for (int i = -3; i <= 3; i++)
            {
                Vector2 bow = middle + (ahead * (half + (3f * px) - (MathF.Abs(i) * 2f * px))) + (aside * (i * 3f * px));
                PixelGround.Block(batch, px, (int)MathF.Floor(bow.X / px), (int)MathF.Floor(bow.Y / px), 2, 1, s_bright);
            }

            float drift = still ? 0f : (time * 2f) - MathF.Floor(time * 2f);
            for (int i = 0; i < WakeCells; i++)
            {
                float back = half + ((i + drift) * 4f * px);
                float spread = ((i % 2 == 0) ? 1f : -1f) * (2f + (i * 0.9f)) * px;
                Vector2 cell = middle - (ahead * back) + (aside * spread);
                ColorRgba colour = i < WakeCells / 2 ? s_bright : s_melt;
                PixelGround.Block(batch, px, (int)MathF.Floor(cell.X / px), (int)MathF.Floor(cell.Y / px), 3 - (i / 4), 1,
                    colour with { A = (byte)(255 - (i * 22)) });
            }
        }

        if (!splash)
        {
            return;
        }

        int span = Math.Max(1, line.To - line.From);
        for (int i = 0; i < SplashDrops; i++)
        {
            int column = line.From - 4 + (i * (span + 8) / SplashDrops);
            int up = 3 + (((i * 5) + 2) % 7);
            PixelGround.Block(batch, px, column, row - up, 2, 2, s_melt);
            PixelGround.Block(batch, px, column, row - up - 1, 1, 1, s_bright);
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
            int tall = still ? 1 : 1 + (int)(1f * (1f + MathF.Sin((time * 7f) + (i * 2.4f) + (seed % 11))));
            PixelGround.Block(batch, px, column, row - tall, 1, tall, s_melt);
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
