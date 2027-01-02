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
    private const int WakeCells = 24;
    private const int NoseWaves = 3;
    private const int WaveCells = 7;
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
    /// Paints what a swimming beast makes of the lava along <paramref name="curve"/>, where it is cut off: a glowing rim
    /// from <paramref name="left"/> to <paramref name="right"/>, uneven in length and strength; short curved waves running
    /// back from the nose and a fading wake when it moves; and the splash of its fall when <paramref name="splash"/>.
    /// </summary>
    public static void Swim(
        GeometryBatch batch, ReadOnlySpan<Vector2> curve, float left, float right, Vector2 velocity, float time, uint seed, bool still,
        bool splash)
    {
        float px = PixelGround.Pixel(batch);
        float clock = still ? 0f : time;
        Rim(batch, curve, left, right, clock, seed);
        if (velocity.LengthSquared() > SwimMoving * SwimMoving)
        {
            Waves(batch, curve, left, right, velocity.X >= 0f ? 1f : -1f, clock);
            Wake(batch, curve, left, right, Vector2.Normalize(velocity));
        }

        if (!splash)
        {
            return;
        }

        int from = (int)MathF.Floor(left / px);
        int span = Math.Max(1, (int)MathF.Ceiling(right / px) - from);
        int row = (int)MathF.Floor(SurfaceCurve.At(curve, (left + right) * 0.5f) / px);
        for (int i = 0; i < SplashDrops; i++)
        {
            int column = from - 4 + (i * (span + 8) / SplashDrops);
            int up = 3 + (((i * 5) + 2) % 7);
            PixelGround.Block(batch, px, column, row - up, 2, 2, s_melt);
            PixelGround.Block(batch, px, column, row - up - 1, 1, 1, s_bright);
        }
    }

    // Lit only where the body meets the melt: its strength wanders along it, so it breaks and gathers slowly.
    private static void Rim(GeometryBatch batch, ReadOnlySpan<Vector2> curve, float left, float right, float time, uint seed)
    {
        float px = PixelGround.Pixel(batch);
        int to = (int)MathF.Ceiling(right / px);
        for (int column = (int)MathF.Floor(left / px); column < to; column++)
        {
            float strength = 0.75f + (0.55f * MathF.Sin((column * 0.55f) + (time * 1.3f) + (seed % 11)))
                + (0.4f * MathF.Sin((column * 0.21f) - (time * 0.8f)));
            if (strength < 0.3f)
            {
                continue;
            }

            int row = (int)MathF.Floor(SurfaceCurve.At(curve, (column + 0.5f) * px) / px);
            ColorRgba colour = strength > 1f ? s_bright : s_melt;
            byte alpha = (byte)(255f * MathF.Min(1f, 0.45f + (strength * 0.4f)));
            PixelGround.Block(batch, px, column, row, 1, strength > 1.35f ? 2 : 1, colour with { A = alpha });
        }
    }

    // Short arcs that are born at the nose and run back down the flanks, fading.
    private static void Waves(GeometryBatch batch, ReadOnlySpan<Vector2> curve, float left, float right, float heading, float time)
    {
        float px = PixelGround.Pixel(batch);
        float nose = heading > 0f ? right : left;
        float run = (right - left) * 0.6f;
        for (int wave = 0; wave < NoseWaves; wave++)
        {
            float turn = (time * 0.8f) + (wave / (float)NoseWaves);
            float age = turn - MathF.Floor(turn);
            float head = nose + (heading * ((2f * px) - (age * run)));
            byte alpha = (byte)(255f * (1f - (age * age)));
            for (int cell = 0; cell < WaveCells; cell++)
            {
                float x = head - (heading * cell * px);
                float y = SurfaceCurve.At(curve, x) + (px * (1f + (age * 3f) + (cell * cell * 0.08f)));
                ColorRgba colour = cell < WaveCells / 2 ? s_bright : s_melt;
                PixelGround.Block(batch, px, (int)MathF.Floor(x / px), (int)MathF.Floor(y / px), 2, 1, colour with { A = alpha });
            }
        }
    }

    // Two lines that open behind it and fade into the lake.
    private static void Wake(GeometryBatch batch, ReadOnlySpan<Vector2> curve, float left, float right, Vector2 ahead)
    {
        float px = PixelGround.Pixel(batch);
        Vector2 aside = new(-ahead.Y, ahead.X);
        float end = ahead.X >= 0f ? left : right;
        Vector2 stern = new(end, SurfaceCurve.At(curve, end));
        for (int cell = 0; cell < WakeCells; cell++)
        {
            Vector2 middle = stern - (ahead * cell * px);
            Vector2 open = aside * (px * (1f + (cell * 0.28f)));
            float age = cell / (float)WakeCells;
            ColorRgba colour = (age < 0.4f ? s_bright : s_melt) with { A = (byte)(255f * (1f - age)) };
            PixelGround.Block(batch, px, (int)MathF.Floor((middle.X + open.X) / px), (int)MathF.Floor((middle.Y + open.Y) / px), 2, 1, colour);
            PixelGround.Block(batch, px, (int)MathF.Floor((middle.X - open.X) / px), (int)MathF.Floor((middle.Y - open.Y) / px), 2, 1, colour);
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
