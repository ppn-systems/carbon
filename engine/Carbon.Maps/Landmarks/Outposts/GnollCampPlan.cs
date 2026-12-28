// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>A camp behind stakes: a round stockade, a square one or a horseshoe, its tents and plunder placed by rolls.</summary>
internal static class GnollCampPlan
{
    public static void Draw(OutpostGrid grid, int shape, ref DeterministicRandom random)
    {
        int radius = random.NextInt(6, 8);
        int halfWidth = random.NextInt(5, 8);
        int halfHeight = random.NextInt(5, 7);
        int gate = random.NextInt(0, 4);
        for (int y = -OutpostLayouts.Reach; y <= OutpostLayouts.Reach; y++)
        {
            for (int x = -OutpostLayouts.Reach; x <= OutpostLayouts.Reach; x++)
            {
                bool wall = shape == 1
                    ? (Math.Abs(x) == halfWidth && Math.Abs(y) <= halfHeight - 1) ||
                      (Math.Abs(y) == halfHeight && Math.Abs(x) <= halfWidth - 1)
                    : OutpostGrid.OnRing(x, y, radius);
                if (wall && !IsGate(x, y, gate, shape))
                {
                    _ = grid.TryPut(x, y, 'S');
                }
            }
        }

        grid.PlaceLeader(ref random);
        grid.Scatter(ref random, 'T', random.NextInt(2, 5), near: 3, far: 5, apart: 4);
        grid.Scatter(ref random, 'c', random.NextInt(1, 3), near: 2, far: 4, apart: 3);
        grid.Scatter(ref random, 'C', random.NextInt(2, 6), near: 3, far: 5, apart: 1);
        grid.Scatter(ref random, 'g', 8, near: 2, far: 5, apart: 2);
        grid.PlaceChestAndFire(ref random);
    }

    // A horseshoe has one wide mouth; the others have two gates facing each other.
    private static bool IsGate(int x, int y, int gate, int shape)
    {
        (int along, int across) = (gate & 1) == 0 ? (y, x) : (x, y);
        if (shape == 2)
        {
            return ((gate & 2) == 0 ? along : -along) > 2;
        }

        return Math.Abs(across) <= 1 && along != 0;
    }
}
