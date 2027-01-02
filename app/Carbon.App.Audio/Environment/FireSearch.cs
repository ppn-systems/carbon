// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.App.Audio.Environment;

/// <summary>Finds the nearest campfire, lit furnace and deep shaft around the hero.</summary>
public static class FireSearch
{
    /// <summary>Tiles around the hero in which a fire is heard.</summary>
    public const int RadiusTiles = 7;

    /// <summary>Looks around the hero's tile.</summary>
    /// <param name="buildings">Structures of the world.</param>
    /// <param name="heroTileX">Hero tile X.</param>
    /// <param name="heroTileY">Hero tile Y.</param>
    /// <param name="tileSize">Size of a tile in world pixels.</param>
    public static NearbyFires Around(BuildingGrid buildings, int heroTileX, int heroTileY, float tileSize)
    {
        ArgumentNullException.ThrowIfNull(buildings);
        Vector2? furnace = null;
        Vector2? campfire = null;
        Vector2? shaft = null;
        int nearestShaft = int.MaxValue;
        int nearestCampfire = int.MaxValue;
        int nearestFurnace = int.MaxValue;
        for (int dy = -RadiusTiles; dy <= RadiusTiles; dy++)
        {
            for (int dx = -RadiusTiles; dx <= RadiusTiles; dx++)
            {
                if (!buildings.TryGetStructure(heroTileX + dx, heroTileY + dy, out StructureTile st) || st.IsDestroyed)
                {
                    continue;
                }

                int d2 = (dx * dx) + (dy * dy);
                Vector2 middle = new((heroTileX + dx + 0.5f) * tileSize, (heroTileY + dy + 0.5f) * tileSize);
                if (st.Type == StructureKind.Campfire && d2 < nearestCampfire)
                {
                    nearestCampfire = d2;
                    campfire = middle;
                }
                else if (st.Type == StructureKind.Furnace && st.DoorState == DoorState.Open && d2 < nearestFurnace)
                {
                    // A furnace burns while its structure says so (see BuildingGrid.SetFurnaceLit), window or none.
                    nearestFurnace = d2;
                    furnace = middle;
                }
                else if (st.Type is StructureKind.DeepShaft or StructureKind.DeepAscent && d2 < nearestShaft)
                {
                    nearestShaft = d2;
                    shaft = middle;
                }
            }
        }

        return new NearbyFires(furnace, campfire, shaft);
    }
}
