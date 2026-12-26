// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>
/// How deep the unexplored eats along one border line of the world: bays and tongues <see cref="MinSpan"/> to
/// <see cref="MaxSpan"/> tiles long, with teeth of up to two tiles on them. A function of the world place alone, so the two
/// chunks beside a line read the same edge.
/// </summary>
internal static class EdgeWave
{
    public const int MinDepth = 3;
    public const int MaxDepth = 13;
    public const int MinSpan = 16;
    public const int MaxSpan = 40;

    // The wave turns at knots this far apart, each set off by up to half the difference of the spans.
    private const int Spacing = (MinSpan + MaxSpan) / 2;
    private const int Jitter = (MaxSpan - MinSpan) / 4;
    private const int KnotSalt = 11;
    private const int HeightSalt = 23;
    private const int ToothSalt = 31;

    /// <summary>Gets the depth at <paramref name="along"/> of the border line <paramref name="border"/>.</summary>
    /// <param name="along">The world tile along the line.</param>
    /// <param name="border">The world tile the line runs at.</param>
    /// <param name="salt">Which way the line runs.</param>
    public static int Depth(int along, int border, int salt)
    {
        int knot = FloorDiv(along, Spacing);
        while (Knot(knot, border, salt) > along)
        {
            knot--;
        }

        while (Knot(knot + 1, border, salt) <= along)
        {
            knot++;
        }

        int from = Knot(knot, border, salt);
        float t = (along - from) / (float)(Knot(knot + 1, border, salt) - from);
        t = t * t * (3f - (2f * t));
        float low = Height(knot, border, salt);
        float depth = low + ((Height(knot + 1, border, salt) - low) * t);
        return Toothed((int)MathF.Round(depth), along, border, salt);
    }

    private static int Knot(int knot, int border, int salt) =>
        (knot * Spacing) + (int)(TileHash.At(knot, border, salt + KnotSalt) % ((2 * Jitter) + 1)) - Jitter;

    // Tongues reach out at the even knots, bays bite in at the odd ones.
    private static float Height(int knot, int border, int salt)
    {
        int spread = (int)(TileHash.At(knot, border, salt + HeightSalt) % 2);
        return (knot & 1) == 0 ? MinDepth + spread : MaxDepth - 3 + spread;
    }

    // Teeth of up to two tiles in blocks of four and six. The blocks take turns being even and odd in depth, so the
    // edge steps at the end of every block whatever the wave does there.
    private static int Toothed(int wave, int along, int border, int salt)
    {
        int group = FloorDiv(along, 10);
        int block = (group * 2) + (along - (group * 10) >= 4 ? 1 : 0);
        return ((wave ^ block) & 1) == 0 ? wave + ((int)(TileHash.At(block, border, salt + ToothSalt) % 2) * 2) : wave + 1;
    }

    private static int FloorDiv(int value, int by) => (value / by) - (value % by < 0 ? 1 : 0);
}
