// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Maps.Caverns;

/// <summary>
/// Where the boss and the crypt chest of a pocket's largest great hall stand, in world tiles. Both are walkable and away from
/// the exit ladder (ADR-077).
/// </summary>
internal readonly record struct GrandHallSites((int TileX, int TileY) BossTile, (int TileX, int TileY) ChestTile)
{
    public static bool TrySelect(CavernLayout layout, CavernFloor floor, in CaveEntranceSite site, out GrandHallSites sites)
    {
        const int HalfExtent = CavernPocketPlan.HalfExtent;
        const int GridSize = CavernPocketPlan.GridSize;
        const int MinExitDistSq = 12 * 12;
        IReadOnlyList<CavernChamber> chambers = layout.Chambers;

        CavernChamber? primary = null;
        float bestArea = -1f;
        for (int i = 0; i < chambers.Count; i++)
        {
            CavernChamber ch = chambers[i];
            if (ch.Kind != CavernChamberKind.GrandHall)
            {
                continue;
            }

            float area = ch.RadiusX * ch.RadiusY;
            if (area > bestArea)
            {
                bestArea = area;
                primary = ch;
            }
        }

        if (primary is null)
        {
            sites = default;
            return false;
        }

        int centerX = Math.Clamp(HalfExtent + (int)MathF.Round(primary.Value.LocalX), 2, GridSize - 3);
        int centerY = Math.Clamp(HalfExtent + (int)MathF.Round(primary.Value.LocalY), 2, GridSize - 3);

        if (!floor.TryFindWalkableNear(centerX, centerY, maxRadius: 14, MinExitDistSq, (-1, -1), preferMargin: true, out (int X, int Y) bossLocal) &&
            !floor.TryFindWalkableNear(centerX, centerY, maxRadius: 14, MinExitDistSq, (-1, -1), preferMargin: false, out bossLocal))
        {
            sites = default;
            return false;
        }

        int targetChestX = Math.Clamp(bossLocal.X + 2, 2, GridSize - 3);
        int targetChestY = bossLocal.Y;
        if (!floor.TryFindWalkableNear(targetChestX, targetChestY, maxRadius: 6, MinExitDistSq, bossLocal, preferMargin: true, out (int X, int Y) chestLocal) &&
            !floor.TryFindWalkableNear(bossLocal.X, bossLocal.Y, maxRadius: 8, MinExitDistSq, bossLocal, preferMargin: false, out chestLocal))
        {
            sites = default;
            return false;
        }

        sites = new GrandHallSites(
            (site.TileX + (bossLocal.X - HalfExtent), site.TileY + (bossLocal.Y - HalfExtent)),
            (site.TileX + (chestLocal.X - HalfExtent), site.TileY + (chestLocal.Y - HalfExtent)));
        return true;
    }
}
