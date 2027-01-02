// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Physics.Obstacles;

namespace Carbon.Maps.Streaming;

/// <summary>How fast a body moves where it stands: on a floor, in water or lava by its depth, or on the terrain's own.</summary>
internal sealed class TerrainSpeed(TileGround ground, PieceStore pieces, WorldWater water)
{
    public float Multiplier(Vector2 worldPosition, uint terrainMask) =>
        TerrainMask.IsWaterBound(terrainMask) || (TerrainMask.IgnoresLava(terrainMask) && this.IsLava(worldPosition))
            ? 1f
            : this.Multiplier(worldPosition);

    public float Multiplier(Vector2 worldPosition)
    {
        (int tx, int ty) = TileSpace.TileOf(worldPosition, ground.TileSize);
        if (pieces.TryGet(tx, ty, out StructureTile structure) && !structure.IsSolid && structure.MoveSpeedMultiplier > 0f)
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

        if (BiomeLand.IsLava(in tile))
        {
            // Heavy to move in, by the water's own speeds: from those of its shore to that of swimming (water.json).
            float depth = LavaWading.DepthAt(ground, worldPosition);
            return water.Rules.SpeedAtDepth(WaterDepth.MinDepth + (depth * (WaterDepth.MediumFrom - WaterDepth.MinDepth)));
        }

        return tile.MoveSpeedMultiplier;
    }

    private bool IsLava(Vector2 worldPosition)
    {
        (int tx, int ty) = TileSpace.TileOf(worldPosition, ground.TileSize);
        MapTile tile = ground.PeekTile(tx, ty);
        return BiomeLand.IsLava(in tile);
    }
}
