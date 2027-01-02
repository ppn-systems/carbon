// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.App.Audio.Environment;

/// <summary>Finds the nearest campfire and the nearest lit furnace around the hero, and a shaft, whose wind is heard as far.</summary>
public static class FireSearch
{
    /// <summary>Tiles around the hero in which a fire is heard.</summary>
    public const int RadiusTiles = 7;

    /// <summary>Looks around the hero's tile.</summary>
    /// <param name="buildings">Structures of the world.</param>
    /// <param name="heroTileX">Hero tile X.</param>
    /// <param name="heroTileY">Hero tile Y.</param>
    /// <param name="tileSize">Size of a tile in world pixels.</param>
    /// <param name="shaft">Middle of the shaft of a mine within earshot (ADR-227 D1), or <see langword="null"/>.</param>
    public static NearbyFires Around(BuildingGrid buildings, int heroTileX, int heroTileY, float tileSize, out Vector2? shaft)
    {
        shaft = null;
        ArgumentNullException.ThrowIfNull(buildings);
        Vector2? furnace = null;
        Vector2? campfire = null;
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
                else if (st.Type == StructureKind.DeepShaft)
                {
                    // A mine has one.
                    shaft = middle;
                }
                else if (st.Type == StructureKind.Furnace && st.DoorState == DoorState.Open && d2 < nearestFurnace)
                {
                    // A furnace burns while its structure says so (see BuildingGrid.SetFurnaceLit), window or none.
                    nearestFurnace = d2;
                    furnace = middle;
                }
            }
        }

        return new NearbyFires(furnace, campfire);
    }
}
