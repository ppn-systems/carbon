// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>
/// A tower fallen down: a round keep, a square one with corner turrets, or a small keep in what is left of a bailey. One
/// side has collapsed and its stones lie outward.
/// </summary>
internal static class WatchtowerPlan
{
    public static void Draw(OutpostGrid grid, int shape, ref DeterministicRandom random)
    {
        int half = shape == 2 ? 3 : random.NextInt(4, 6);
        int fallen = random.NextInt(0, 8);
        for (int y = -OutpostLayouts.Reach; y <= OutpostLayouts.Reach; y++)
        {
            for (int x = -OutpostLayouts.Reach; x <= OutpostLayouts.Reach; x++)
            {
                int far = Math.Max(Math.Abs(x), Math.Abs(y));
                bool wall = shape == 0 ? OutpostGrid.OnRing(x, y, half + 1) : far == half;
                bool turret = shape == 1 && Math.Abs(Math.Abs(x) - half) <= 1 && Math.Abs(Math.Abs(y) - half) <= 1 &&
                    far == half + 1;
                bool bailey = shape == 2 && far == OutpostLayouts.Reach && random.NextBool(0.55f);
                if (!wall && !turret && !bailey)
                {
                    continue;
                }

                int turn = (OutpostGrid.Octant(x, y) - fallen + 8) % 8;
                if (turn == 0)
                {
                    _ = grid.TryPut(x + (Math.Sign(x) * random.NextInt(0, 3)), y + (Math.Sign(y) * random.NextInt(0, 3)), 'u');
                }
                else if (!random.NextBool(turn is 1 or 7 ? 0.45f : 0.12f))
                {
                    _ = grid.TryPut(x, y, 'W');
                }
            }
        }

        grid.PlaceLeader(ref random);
        grid.Scatter(ref random, 'p', random.NextInt(2, 5), near: 3, far: 3, apart: 3);
        grid.Scatter(ref random, 'u', random.NextInt(8, 16), near: 2, far: 7, apart: 1);
        grid.Scatter(ref random, 'g', 8, near: 2, far: 6, apart: 3);
        grid.PlaceChestAndFire(ref random);
    }
}
