// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;

/// <summary>
/// Where the rocks of a rock shore gather, and the stones that stand in the water there: a group every other tile along
/// the coast, so a quiet stretch lies between. The bake draws them and the foam breaks on them.
/// </summary>
internal static class ShoreStones
{
    /// <summary>The most stones of one edge.</summary>
    public const int Most = 3;

    /// <summary>Gets whether a group of rocks lies on the edge: on every other tile along its axis.</summary>
    public static bool Gathers(in GroundEdge edge) =>
        ((int)MathF.Floor((edge.From + edge.To) * 0.5f / (edge.To - edge.From)) & 1) == 0;

    /// <summary>Lays out the stones of <paramref name="edge"/>, two or three or none; returns how many.</summary>
    public static int Layout(in GroundEdge edge, uint seed, Span<ShoreStone> stones)
    {
        ShoreRandom random = new(seed ^ 0x57Eu);
        if (!Gathers(in edge) || !random.Chance(75))
        {
            return 0;
        }

        int count = random.Next(2, Most);
        int along = random.Next(1, 3);
        int end = (int)edge.Pixels;
        for (int i = 0; i < count; i++)
        {
            int width = random.Next(5, 6);

            // With its wash a stone ends where the side does.
            if (along + width + 1 > end)
            {
                return i;
            }

            stones[i] = new ShoreStone(along, random.Next(6, 7) + (i == 1 ? 2 : 0), width, width - random.Next(1, 2));
            along += width + random.Next(0, 1) - 1;
        }

        return count;
    }
}
