// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Maps.Caverns.Kinds;

namespace Carbon.Maps.Caverns;

/// <summary>Fills a carved pocket with the things of its kind, and leaves every way through it open (ADR-194).</summary>
internal static class CavernFurnishing
{
    public static void Furnish(
        ulong seed,
        ulong pocketSeed,
        in CaveEntranceSite site,
        float tileSize,
        CavernFloor floor,
        CavernLayout layout,
        GrandHallSites? hall,
        (int X, int Y)[] caches,
        (int X, int Y)? motherlode,
        MineCatalog mines,
        List<CavernPropEntry> props)
    {
        const int HalfExtent = CavernPocketPlan.HalfExtent;
        MineRow row = mines[mines.KindOf(site.SurfaceBiome)];
        List<(int X, int Y)> clear = [.. caches];
        if (motherlode is { } mass)
        {
            clear.Add(mass);
        }

        if (hall is GrandHallSites sites)
        {
            clear.Add((sites.BossTile.TileX - site.TileX + HalfExtent, sites.BossTile.TileY - site.TileY + HalfExtent));
            clear.Add((sites.ChestTile.TileX - site.TileX + HalfExtent, sites.ChestTile.TileY - site.TileY + HalfExtent));
        }

        CavernPropPopulator populator = new(
            floor,
            new CavernOrePlacer(seed, row.OresAt(site.ZoneTier)),
            new CavernScatterPlacer(row),
            new CavernTrapPlacer(row, mines.TrapDensity(site.ZoneTier)));
        populator.Populate(pocketSeed, in site, tileSize, CollectionsMarshal.AsSpan(clear), props);

        List<(int X, int Y)> places = [.. clear];
        foreach (CavernChamber chamber in layout.Chambers)
        {
            if (floor.TryFindWalkableNear(
                    HalfExtent + (int)chamber.LocalX, HalfExtent + (int)chamber.LocalY, maxRadius: 8, minExitDistSq: 0,
                    forbidden: (-1, -1), preferMargin: true, out (int X, int Y) middle))
            {
                places.Add(middle);
            }
        }

        CavernSafeWays.Clear(floor, mines, in site, tileSize, props, CollectionsMarshal.AsSpan(places));
    }
}
