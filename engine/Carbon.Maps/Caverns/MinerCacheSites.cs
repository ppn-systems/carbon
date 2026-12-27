// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Primitives.Hashing;

namespace Carbon.Maps.Caverns;

/// <summary>
/// Where a pocket's one or two miner's caches stand (ADR-194 D5): at the back of the ore alcoves farthest from the crypt.
/// Tiles are counted from the pocket's corner.
/// </summary>
internal static class MinerCacheSites
{
    /// <summary>No cache stands nearer the warden or his chest than this, in tiles.</summary>
    public const int CryptClearTiles = 20;

    public static (int X, int Y)[] Select(
        ulong pocketSeed, CavernLayout layout, CavernFloor floor, in CaveEntranceSite site, GrandHallSites? hall,
        (int X, int Y)? motherlode)
    {
        List<((int X, int Y) Tile, int Distance)> found = [];
        foreach (CavernChamber chamber in layout.Chambers)
        {
            if (chamber.Kind != CavernChamberKind.OreAlcove || !TryStand(floor, chamber, out (int X, int Y) tile))
            {
                continue;
            }

            int distance = DistanceFromCrypt(in site, hall, tile);
            if (distance >= CryptClearTiles * CryptClearTiles && !IsAtMotherlode(motherlode, tile))
            {
                found.Add((tile, distance));
            }
        }

        found.Sort(static (a, b) => b.Distance.CompareTo(a.Distance));
        int count = Math.Min(found.Count, 1 + (int)(SpatialHash.Hash(pocketSeed, 0xCAC4E, 0) & 1UL));
        (int X, int Y)[] caches = new (int X, int Y)[count];
        for (int i = 0; i < count; i++)
        {
            caches[i] = found[i].Tile;
        }

        return caches;
    }

    // A cache never stands in the alcove the mass fills.
    private static bool IsAtMotherlode((int X, int Y)? motherlode, (int X, int Y) tile) =>
        motherlode is (int x, int y) && Sq(x - tile.X, y - tile.Y) <= 100;

    // The tile of the alcove farthest from the ladder that leaves room around it.
    private static bool TryStand(CavernFloor floor, CavernChamber chamber, out (int X, int Y) tile)
    {
        const int HalfExtent = CavernPocketPlan.HalfExtent;
        float length = MathF.Max(1f, MathF.Sqrt((chamber.LocalX * chamber.LocalX) + (chamber.LocalY * chamber.LocalY)));
        float back = MathF.Min(chamber.RadiusX, chamber.RadiusY) * 0.6f;
        int x = HalfExtent + (int)MathF.Round(chamber.LocalX + (chamber.LocalX / length * back));
        int y = HalfExtent + (int)MathF.Round(chamber.LocalY + (chamber.LocalY / length * back));
        return floor.TryFindWalkableNear(
            x, y, maxRadius: 8, minExitDistSq: 36, forbidden: (-1, -1), preferMargin: true, out tile);
    }

    private static int DistanceFromCrypt(in CaveEntranceSite site, GrandHallSites? hall, (int X, int Y) tile)
    {
        if (hall is not GrandHallSites sites)
        {
            return int.MaxValue;
        }

        int wx = site.TileX + tile.X - CavernPocketPlan.HalfExtent;
        int wy = site.TileY + tile.Y - CavernPocketPlan.HalfExtent;
        return Math.Min(Sq(wx - sites.BossTile.TileX, wy - sites.BossTile.TileY), Sq(wx - sites.ChestTile.TileX, wy - sites.ChestTile.TileY));
    }

    private static int Sq(int x, int y) => (x * x) + (y * y);
}
