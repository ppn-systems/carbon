// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>One stone of a rock shore: along the edge, out from the line into the water, and its size, in art pixels.</summary>
internal readonly record struct ShoreStone(int Along, int Out, int Width, int Height);

/// <summary>
/// Where the stones of a rock shore stand: a group on some edges, bare stretches on the others. The bake draws them and
/// the foam breaks on those that stand in the water.
/// </summary>
internal static class ShoreStones
{
    /// <summary>The most stones of one edge.</summary>
    public const int Most = 4;

    /// <summary>Lays out the stones of the edge with <paramref name="seed"/>; returns how many.</summary>
    public static int Layout(uint seed, Span<ShoreStone> stones)
    {
        ShoreRandom random = new(seed ^ 0x57Eu);
        if (!random.Chance(58))
        {
            return 0;
        }

        int count = random.Next(2, Most);
        int along = random.Next(0, 8);
        for (int i = 0; i < count; i++)
        {
            int width = random.Next(3, 6);
            bool wet = i == 1 || (i == 3 && random.Chance(60));
            stones[i] = new ShoreStone(along, wet ? random.Next(3, 7) : -random.Next(1, 3), width, Math.Max(2, width - random.Next(1, 2)));
            along += width - (wet ? 2 : 0) + random.Next(0, 2);
        }

        return count;
    }
}
