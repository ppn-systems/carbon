// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Noise;

namespace Carbon.Maps.Caverns;

/// <summary>Sets how high each tile of a finished floor stands: walls, the floor, and terraces in the great halls.</summary>
internal static class CavernHeights
{
    public static void Set(CavernFloor floor, FractalNoise2D floorNoise)
    {
        const int HalfExtent = CavernPocketPlan.HalfExtent;
        const int GridSize = CavernPocketPlan.GridSize;
        for (int y = 0; y < GridSize; y++)
        {
            for (int x = 0; x < GridSize; x++)
            {
                if (!floor.IsWalkable(x, y))
                {
                    floor.SetHeight(x, y, 2);
                    continue;
                }

                if (floor.ChamberKindAt(x, y) == CavernChamberKind.GrandHall)
                {
                    int dx = x - HalfExtent;
                    int dy = y - HalfExtent;
                    if ((dx * dx) + (dy * dy) >= 18 * 18 && floor.HasFloorMargin(x, y, margin: 3))
                    {
                        float terrace = floorNoise.Evaluate(x * 0.11f, y * 0.11f, octaves: 2);
                        if (terrace >= 0.57f)
                        {
                            floor.SetHeight(x, y, 1);
                            continue;
                        }
                    }
                }

                floor.SetHeight(x, y, 0);
            }
        }
    }
}
