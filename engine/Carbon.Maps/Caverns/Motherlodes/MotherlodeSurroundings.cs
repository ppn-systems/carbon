// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Maps.Caverns.Motherlodes;

/// <summary>
/// What lies round a motherlode (ADR-194 D7, D9): the rock of the last tunnel that shows its seam, and the places a pack
/// comes out of. Both are read from the floor, so that the server and every client find the same.
/// </summary>
internal static class MotherlodeSurroundings
{
    /// <summary>The nearest a pack comes out, in tiles.</summary>
    public const int PackMinTiles = 12;

    private const int PackMaxSteps = 24;
    private const int SeamSteps = 40;
    private const int SeamTiles = 40;
    private const int WallReach = 6;
    private const int Mouths = 6;
    private const int Octants = 8;

    public static (int X, int Y)[] Seam(CavernFloor floor, CavernWays fromLadder, (int X, int Y) lode)
    {
        List<(int X, int Y)> seam = [];
        HashSet<(int X, int Y)> taken = [];
        int step = 0;
        foreach ((int x, int y) in fromLadder.WayBack(lode))
        {
            if (++step > SeamSteps || seam.Count >= SeamTiles)
            {
                break;
            }

            if (step < 3)
            {
                continue;
            }

            // The wall met first on the north and on each side: the faces that look into the tunnel.
            foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(0, -1), (-1, 0), (1, 0)])
            {
                AddWall(floor, (x, y), (dx, dy), seam, taken);
            }
        }

        return [.. seam];
    }

    public static (int X, int Y)[] MouthsOf(CavernFloor floor, (int X, int Y) lode)
    {
        const int Grid = CavernPocketPlan.GridSize;
        CavernWays ways = CavernWays.From(floor, lode);
        (int X, int Y)[] best = new (int X, int Y)[Octants];
        int[] farthest = new int[Octants];
        for (int y = 2; y < Grid - 2; y++)
        {
            for (int x = 2; x < Grid - 2; x++)
            {
                int dx = x - lode.X;
                int dy = y - lode.Y;
                int steps = ways.StepsTo((x, y));
                int apart = (dx * dx) + (dy * dy);
                if (steps < 0 || steps > PackMaxSteps || apart < PackMinTiles * PackMinTiles || !floor.HasFloorMargin(x, y, 1))
                {
                    continue;
                }

                // One mouth to each eighth of the round, the farthest of it.
                int sector = (dy < 0 ? 4 : 0) + (dx < 0 ? 2 : 0) + (Math.Abs(dx) < Math.Abs(dy) ? 1 : 0);
                if (apart > farthest[sector])
                {
                    farthest[sector] = apart;
                    best[sector] = (x, y);
                }
            }
        }

        List<(int X, int Y)> mouths = [];
        for (int i = 0; i < Octants && mouths.Count < Mouths; i++)
        {
            if (farthest[i] > 0)
            {
                mouths.Add(best[i]);
            }
        }

        return [.. mouths];
    }

    private static void AddWall(
        CavernFloor floor, (int X, int Y) from, (int X, int Y) towards, List<(int X, int Y)> seam, HashSet<(int X, int Y)> taken)
    {
        const int Grid = CavernPocketPlan.GridSize;
        for (int reach = 1; reach <= WallReach; reach++)
        {
            int x = from.X + (towards.X * reach);
            int y = from.Y + (towards.Y * reach);
            if (x <= 0 || y <= 0 || x >= Grid - 1 || y >= Grid - 1)
            {
                return;
            }

            if (!floor.IsWalkable(x, y))
            {
                if (seam.Count < SeamTiles && taken.Add((x, y)))
                {
                    seam.Add((x, y));
                }

                return;
            }
        }
    }
}
