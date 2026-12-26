// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Physics.Obstacles;

namespace Carbon.Maps.Streaming;

/// <summary>How fast a body moves where it stands: on a floor, in water by its depth, or on the terrain's own.</summary>
internal sealed class TerrainSpeed(TileGround ground, BuildingGrid buildings, WorldWater water)
{
    public float Multiplier(Vector2 worldPosition, uint terrainMask) =>
        TerrainMask.IsWaterBound(terrainMask) ? 1f : this.Multiplier(worldPosition);

    public float Multiplier(Vector2 worldPosition)
    {
        int tx = (int)MathF.Floor(worldPosition.X / ground.TileSize);
        int ty = (int)MathF.Floor(worldPosition.Y / ground.TileSize);
        if (buildings.TryGetStructure(tx, ty, out StructureTile structure) && !structure.IsSolid && structure.MoveSpeedMultiplier > 0f)
        {
            return structure.MoveSpeedMultiplier;
        }

        MapTile tile = ground.PeekTile(tx, ty);
        if (tile.Biome == BiomeKind.VolcanicAshland && tile.IsSolid)
        {
            return 0f;
        }

        if (WaterWading.IsWater(tile.Biome))
        {
            // Wading, swimming and diving slow with depth (water.json, ADR-032 D10), blended across tiles.
            return water.Rules.SpeedAtDepth(water.GetWaterDepthAt(worldPosition));
        }

        return tile.MoveSpeedMultiplier;
    }
}
