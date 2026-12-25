// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>
/// How bright each cell of a sprinkler's spray is: the cells of a jet light up one after the other outward and fade, and
/// every second jet is half a turn behind. A pure function of time; without motion every cell is steady.
/// </summary>
internal static class SprayPulse
{
    /// <summary>One pass of a jet, in seconds.</summary>
    public const float Period = 0.6f;

    private const float Dim = 40f;
    private const float Bright = 200f;
    private const byte Steady = 120;

    /// <summary>Gets the alpha of a cell; cells count outward from the head, 0 to <paramref name="cells"/> - 1.</summary>
    public static byte AlphaOf(float time, int jet, int cell, int cells, bool still)
    {
        if (still)
        {
            return Steady;
        }

        float turn = (time / Period) - (cell / (float)cells) - ((jet & 1) * 0.5f);
        float since = turn - MathF.Floor(turn);
        return (byte)MathF.Round(Bright - ((Bright - Dim) * since));
    }
}
