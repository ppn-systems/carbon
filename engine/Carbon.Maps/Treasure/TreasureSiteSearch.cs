// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Primitives.Math;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Treasure;

/// <summary>
/// Chooses where a treasure lies (ADR-088 D5). Runs on the thread pool over the generator's pure tile samples, so it
/// neither stalls the tick nor loads chunks. A tile counts as reachable when a path leads from it back to the player over
/// dry land or wadeable water, climbing one level at a time: never by swimming, never through solid ground.
/// </summary>
public static class TreasureSiteSearch
{
    /// <summary>Tiles sampled before giving up; most fail at once on water or rock.</summary>
    private const int MaxCandidates = 256;

    /// <summary>Candidates on open ground that get the costlier reachability check.</summary>
    private const int MaxChecks = 32;

    /// <summary>Tiles one reachability check may visit.</summary>
    private const int MaxVisited = 150_000;

    /// <summary>A path this close to the player counts: the player may stand on a bridge or a boat landing.</summary>
    private const int GoalTiles = 8;

    /// <summary>Finds a reachable dry tile at the given distance from the player, or none.</summary>
    /// <param name="sample">The generator's tile at a position.</param>
    /// <param name="isExcluded">Ground a treasure may not lie on.</param>
    /// <param name="playerX">Tile the player stands on.</param>
    /// <param name="playerY">Tile the player stands on.</param>
    /// <param name="minDistance">Least distance from the player, in tiles.</param>
    /// <param name="maxDistance">Greatest distance from the player, in tiles.</param>
    /// <param name="seed">What makes the choice: the same seed over the same ground chooses the same tile.</param>
    public static (int X, int Y)? Find(
        Func<int, int, MapTile> sample,
        Func<int, int, bool> isExcluded,
        int playerX,
        int playerY,
        int minDistance,
        int maxDistance,
        ulong seed)
    {
        ArgumentNullException.ThrowIfNull(sample);
        ArgumentNullException.ThrowIfNull(isExcluded);
        DeterministicRandom random = new(seed);
        PriorityQueue<(int X, int Y), long> open = new();
        HashSet<(int X, int Y)> visited = [];
        int checks = 0;
        for (int attempt = 0; attempt < MaxCandidates && checks < MaxChecks; attempt++)
        {
            float angle = random.NextFloat() * MathF.Tau;
            float distance = minDistance + 1 + (random.NextFloat() * (maxDistance - minDistance - 2));
            int x = playerX + (int)MathF.Round(DeterministicMath.Cos(angle) * distance);
            int y = playerY + (int)MathF.Round(DeterministicMath.Sin(angle) * distance);
            MapTile tile = sample(x, y);
            if (tile.IsSolid || WaterDepth.TierOf(tile) != WaterDepthTier.Dry || isExcluded(x, y))
            {
                continue;
            }

            checks++;
            if (IsReachable(sample, (x, y), tile.HeightLevel, playerX, playerY, open, visited))
            {
                return (x, y);
            }
        }

        return null;
    }

    // Greedy best-first toward the player: an enclosed pocket or an island runs out of tiles, open land arrives quickly.
    private static bool IsReachable(
        Func<int, int, MapTile> sample,
        (int X, int Y) start,
        byte startHeight,
        int goalX,
        int goalY,
        PriorityQueue<(int X, int Y), long> open,
        HashSet<(int X, int Y)> visited)
    {
        open.Clear();
        visited.Clear();
        Dictionary<(int X, int Y), byte> heights = new() { [start] = startHeight };
        _ = visited.Add(start);
        open.Enqueue(start, 0);
        while (open.TryDequeue(out (int X, int Y) at, out _) && visited.Count < MaxVisited)
        {
            if (Math.Abs(at.X - goalX) <= GoalTiles && Math.Abs(at.Y - goalY) <= GoalTiles)
            {
                return true;
            }

            byte height = heights[at];
            for (int side = 0; side < 4; side++)
            {
                (int X, int Y) next = side switch
                {
                    0 => (at.X + 1, at.Y),
                    1 => (at.X - 1, at.Y),
                    2 => (at.X, at.Y + 1),
                    _ => (at.X, at.Y - 1),
                };
                if (visited.Contains(next))
                {
                    continue;
                }

                MapTile tile = sample(next.X, next.Y);
                if (tile.IsSolid || WaterDepth.TierOf(tile) > WaterDepthTier.Shore || Math.Abs(tile.HeightLevel - height) > 1)
                {
                    continue;
                }

                _ = visited.Add(next);
                heights[next] = tile.HeightLevel;
                long dx = next.X - goalX;
                long dy = next.Y - goalY;
                open.Enqueue(next, (dx * dx) + (dy * dy));
            }
        }

        return false;
    }
}
