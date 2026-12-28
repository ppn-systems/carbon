// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>A cult's ground: a circle of standing stones, an avenue of them to the altar, or a star.</summary>
internal static class AshenAltarPlan
{
    // Twelve places round a circle of six tiles, in order.
    private static readonly (int X, int Y)[] s_circle =
        [(0, -6), (3, -5), (5, -3), (6, 0), (5, 3), (3, 5), (0, 6), (-3, 5), (-5, 3), (-6, 0), (-5, -3), (-3, -5)];

    public static void Draw(OutpostGrid grid, int shape, ref DeterministicRandom random)
    {
        if (shape == 1)
        {
            for (int y = -4; y <= 7; y += random.NextInt(2, 4))
            {
                _ = grid.TryPut(-3, y, 'R');
                _ = grid.TryPut(3, y, 'R');
                _ = grid.TryPut(random.NextBool() ? -2 : 2, y + 1, 't');
            }

            _ = grid.TryPut(0, -4, 'A');
        }
        else
        {
            int step = shape == 0 ? random.NextInt(1, 3) : 3;
            for (int i = 0; i < s_circle.Length; i += step)
            {
                (int x, int y) = s_circle[i];
                _ = grid.TryPut(x, y, 'R');
            }

            int reach = shape == 0 ? 2 : 3;
            _ = grid.TryPut(0, -3, 'A');
            foreach ((int x, int y) in (ReadOnlySpan<(int, int)>)[(-1, -1), (1, -1), (-1, 1), (1, 1)])
            {
                _ = grid.TryPut(x * reach, y * (reach + (shape == 0 ? 1 : 0)), shape == 0 ? 't' : 'R');
            }
        }

        grid.PlaceLeader(ref random);
        grid.Scatter(ref random, 't', random.NextInt(2, 5), near: 3, far: 5, apart: 3);
        grid.Scatter(ref random, 'u', random.NextInt(2, 7), near: 3, far: 7, apart: 2);
        grid.Scatter(ref random, 'g', 8, near: 2, far: 5, apart: 2);
        grid.PlaceChestAndFire(ref random);
    }
}
