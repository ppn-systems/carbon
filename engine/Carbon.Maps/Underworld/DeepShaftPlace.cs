// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Caverns;
using Carbon.Primitives.Hashing;

namespace Carbon.Maps.Underworld;

/// <summary>
/// Where the shaft of a mine stands (ADR-227 D1): far along the walk from the ladder, with floor all round it, clear of the
/// warden, the chest, the caches and the motherlode. It draws from a hash stream of its own, so nothing else in a mine
/// moves with it.
/// </summary>
internal static class DeepShaftPlace
{
    /// <summary>The shaft lies at least this share of the way to the farthest tile of the mine, in percent.</summary>
    public const int FarPercent = 60;

    /// <summary>How far the shaft keeps from the warden, the chest, the caches and the motherlode, in tiles.</summary>
    public const int ClearTiles = 8;

    private const ulong Salt = 0x5AF7D0E9C3B21A47UL;

    public static bool TryChoose(
        ulong seed,
        in CaveEntranceSite site,
        CavernFloor floor,
        in CavernReservedSpots reserved,
        out (int X, int Y) tile)
    {
        const int Grid = DeepShaftFloor.Grid;
        DeepShaftFloor walked = DeepShaftFloor.From(floor, in site, in reserved);
        int[] steps = StepsFromLadder(walked);
        int farthest = 0;
        foreach (int step in steps)
        {
            farthest = Math.Max(farthest, step);
        }

        List<(int X, int Y)> taken = Taken(in site, in reserved);
        int least = ((farthest * FarPercent) + 99) / 100;
        List<int> candidates = [];
        int fallback = -1;
        for (int at = 0; at < steps.Length; at++)
        {
            (int X, int Y) place = (at % Grid, at / Grid);
            if (steps[at] <= 0 || !IsClearOf(taken, place))
            {
                continue;
            }

            if (fallback < 0 || steps[at] > steps[fallback])
            {
                fallback = at;
            }

            if (steps[at] >= least && HasFloorRound(walked, place))
            {
                candidates.Add(at);
            }
        }

        // A mine without a shaft would look broken: where no tile has floor all round, the farthest one serves.
        int chosen = candidates.Count > 0
            ? candidates[(int)(SpatialHash.Hash(seed ^ Salt, site.CellX, site.CellY) % (ulong)candidates.Count)]
            : fallback;
        tile = chosen < 0 ? default : (chosen % Grid, chosen / Grid);
        return chosen >= 0;
    }

    // -1 where no way leads.
    private static int[] StepsFromLadder(DeepShaftFloor floor)
    {
        const int Grid = DeepShaftFloor.Grid;
        int[] steps = new int[CavernPocketPlan.TileCount];
        Array.Fill(steps, -1);
        Queue<int> open = new();
        steps[DeepShaftFloor.Ladder] = 0;
        open.Enqueue(DeepShaftFloor.Ladder);
        while (open.TryDequeue(out int at))
        {
            int x = at % Grid;
            int y = at / Grid;
            Visit(x - 1, y, steps[at]);
            Visit(x + 1, y, steps[at]);
            Visit(x, y - 1, steps[at]);
            Visit(x, y + 1, steps[at]);
        }

        return steps;

        void Visit(int x, int y, int before)
        {
            if (floor.IsOpen(x, y) && steps[(y * Grid) + x] < 0)
            {
                steps[(y * Grid) + x] = before + 1;
                open.Enqueue((y * Grid) + x);
            }
        }
    }

    private static List<(int X, int Y)> Taken(in CaveEntranceSite site, in CavernReservedSpots reserved)
    {
        List<(int X, int Y)> taken = [.. reserved.Caches];
        if (reserved.Motherlode is { } mass)
        {
            taken.Add(mass);
        }

        if (reserved.Hall is GrandHallSites hall)
        {
            taken.Add(DeepShaftFloor.Local(in site, hall.BossTile));
            taken.Add(DeepShaftFloor.Local(in site, hall.ChestTile));
        }

        return taken;
    }

    private static bool IsClearOf(List<(int X, int Y)> taken, (int X, int Y) place)
    {
        foreach ((int x, int y) in taken)
        {
            int dx = place.X - x;
            int dy = place.Y - y;
            if ((dx * dx) + (dy * dy) < ClearTiles * ClearTiles)
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasFloorRound(DeepShaftFloor floor, (int X, int Y) place)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (!floor.IsOpen(place.X + dx, place.Y + dy))
                {
                    return false;
                }
            }
        }

        return true;
    }
}
