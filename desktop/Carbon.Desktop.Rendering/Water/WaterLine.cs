// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.Water;

/// <summary>
/// The row of foam where a body meets the water, in art pixels: the width of the body there and two cells to each side,
/// open in one gap that wanders along it. A pure function of the span and the time.
/// </summary>
/// <param name="From">The first column of the row.</param>
/// <param name="Gap">The first column of the gap.</param>
/// <param name="GapEnd">The column after the gap.</param>
/// <param name="To">The column after the row.</param>
internal readonly record struct WaterLine(int From, int Gap, int GapEnd, int To)
{
    /// <summary>Seconds the gap takes along the row.</summary>
    public const float GapSeconds = 1.6f;

    /// <summary>Cells the row reaches beyond the body.</summary>
    public const int Beyond = 2;

    /// <summary>Cells of the gap.</summary>
    public const int GapCells = 2;

    /// <summary>How opaque the row is.</summary>
    public const byte Alpha = 150;

    /// <summary>Resolves the row of a body whose sides are at <paramref name="left"/> and <paramref name="right"/>.</summary>
    /// <param name="left">The left side of the body at the line, in world units.</param>
    /// <param name="right">The right side.</param>
    /// <param name="pixel">The side of an art pixel.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="seed">What tells one body's gap from another's.</param>
    /// <param name="still">Reduced motion: the gap stays where it is.</param>
    public static WaterLine Of(float left, float right, float pixel, float time, uint seed, bool still)
    {
        int from = (int)MathF.Floor(left / pixel) - Beyond;
        int to = (int)MathF.Ceiling(right / pixel) + Beyond;
        float turn = (still ? 0f : time / GapSeconds) + (seed % 7 * 0.17f);
        int gap = from + 1 + (int)((turn - MathF.Floor(turn)) * Math.Max(0, to - from - GapCells - 2));
        return new WaterLine(from, gap, Math.Min(to, gap + GapCells), to);
    }
}
