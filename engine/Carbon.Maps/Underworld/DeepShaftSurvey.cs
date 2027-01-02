// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;

namespace Carbon.Maps.Underworld;

/// <summary>
/// Finds the shaft of a mine from nothing but its entrance: it makes the mine's plan, reads its floor and reserved places,
/// chooses, and lets the plan go. The choice rests on those alone, never on what stands on the floor.
/// </summary>
internal static class DeepShaftSurvey
{
    public static DeepShaftSite Of(ulong seed, in CaveEntranceSite site, float tileSize, MineCatalog mines)
    {
        if (!site.Exists)
        {
            return default;
        }

        CavernPocketPlan plan = CavernPocketPlan.Build(seed, in site, tileSize, mines);
        using CavernFloor floor = FloorOf(plan, in site);
        CavernReservedSpots reserved = ReservedOf(plan, in site);
        return DeepShaftPlace.TryChoose(seed, in site, floor, in reserved, out (int X, int Y) at)
            ? new DeepShaftSite(
                true, site.TileX + at.X - CavernPocketPlan.HalfExtent, site.TileY + at.Y - CavernPocketPlan.HalfExtent)
            : default;
    }

    /// <summary>Reads the floor of a made plan back.</summary>
    public static CavernFloor FloorOf(CavernPocketPlan plan, in CaveEntranceSite site)
    {
        CavernFloor floor = new();
        for (int y = 0; y < CavernPocketPlan.GridSize; y++)
        {
            for (int x = 0; x < CavernPocketPlan.GridSize; x++)
            {
                _ = plan.TrySampleTile(
                    site.TileX + x - CavernPocketPlan.HalfExtent, site.TileY + y - CavernPocketPlan.HalfExtent, out MapTile tile);
                if (!tile.IsSolid)
                {
                    floor.Open(x, y, default);
                }

                floor.SetHeight(x, y, tile.HeightLevel);
            }
        }

        return floor;
    }

    /// <summary>Reads the reserved places of a made plan back.</summary>
    public static CavernReservedSpots ReservedOf(CavernPocketPlan plan, in CaveEntranceSite site)
    {
        GrandHallSites? hall = plan.HasGrandHall ? new GrandHallSites(plan.GrandHallBossTile, plan.GrandHallChestTile) : null;
        (int X, int Y)[] caches = new (int X, int Y)[plan.MinerCaches.Length];
        for (int i = 0; i < caches.Length; i++)
        {
            caches[i] = DeepShaftFloor.Local(in site, plan.MinerCaches[i]);
        }

        (int X, int Y)? lode = plan.Motherlode is { } mass ? DeepShaftFloor.Local(in site, (mass.TileX, mass.TileY)) : null;
        return new CavernReservedSpots(hall, caches, lode);
    }
}
