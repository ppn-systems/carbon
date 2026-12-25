// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>A run of sand in one row of art pixels, broken once.</summary>
/// <param name="Position">Where its first cell stands.</param>
/// <param name="Lead">Cells before the break.</param>
/// <param name="Gap">Cells of the break.</param>
/// <param name="Tail">Cells after the break.</param>
/// <param name="Color">Its colour, with the fade of its life.</param>
internal readonly record struct SandStreak(Vector2 Position, int Lead, int Gap, int Tail, ColorRgba Color);

/// <summary>
/// Sand blown along the wind, east: bands of three rows that run a short way and die, each band a pure function of its
/// square of the grid and time.
/// </summary>
internal static class SandStreaks
{
    /// <summary>Rows of a band.</summary>
    public const int RowsPerBand = 3;

    /// <summary>How fast a streak runs, in world units a second.</summary>
    public const float Speed = 180f;

    private const float Life = 1.9f;
    private const int ShortestRun = 3;
    private const int LongestRun = 9;

    // Cells between the rows of a band.
    private const int RowStep = 3;

    private static readonly ColorRgba s_lit = new(0xFF, 0xF0, 0xC8, 225);
    private static readonly ColorRgba s_sand = new(0xEC, 0xC8, 0x88, 200);

    /// <summary>Gets row <paramref name="row"/> of band <paramref name="band"/> of a square at <paramref name="time"/>.</summary>
    public static SandStreak Sample(int squareX, int squareY, int band, int row, float time, bool reduceMotion, float pixel)
    {
        uint seed = WildGrid.Seed(squareX, squareY, unchecked((0x534E44u * 31u) + (uint)band));
        float pace = reduceMotion ? 0.5f : 1f;
        float turns = (time * pace / Life) + AmbientAnimator.Hash01(seed, 3);
        float epoch = MathF.Floor(turns);
        float part = turns - epoch;
        uint born = seed ^ ((uint)(int)epoch * 2654435761u);
        Vector2 at = new(
            (squareX + AmbientAnimator.Hash01(born, 4)) * BiomeParticles.GridSize,
            (squareY + AmbientAnimator.Hash01(born, 5)) * BiomeParticles.GridSize);
        at.X += Speed * part * Life;

        // Each row lags the one above by a few cells and has its own length and break.
        uint own = born + ((uint)row * 7919u);
        at += new Vector2(AmbientAnimator.Hash01(own, 6) * 14f * pixel, row * RowStep * pixel);
        int run = ShortestRun + (int)(AmbientAnimator.Hash01(own, 7) * (LongestRun - ShortestRun + 1));
        int gap = 1 + (int)(AmbientAnimator.Hash01(own, 8) * 2f);
        int lead = 1 + (int)(AmbientAnimator.Hash01(own, 9) * (run - 1));
        float fade = Math.Clamp(part / 0.15f, 0f, 1f) * Math.Clamp((1f - part) / 0.25f, 0f, 1f);
        ColorRgba color = row == 0 ? s_lit : s_sand;
        return new SandStreak(at, lead, gap, run - lead, color with { A = (byte)(color.A * fade) });
    }
}
