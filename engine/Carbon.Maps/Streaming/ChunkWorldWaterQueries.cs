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

/// <summary>
/// Allocation-free water depth, wading/swimming state, bridge deck, and terrain movement speed queries for
/// <see cref="ChunkWorld2D"/>.
/// </summary>
internal sealed class ChunkWorldWaterQueries
{
    private readonly ChunkWorld2D _world;
    private readonly BuildingGrid _buildings;
    private readonly float _tileSize;

    public ChunkWorldWaterQueries(ChunkWorld2D world, BuildingGrid buildings, float tileSize)
    {
        _world = world;
        _buildings = buildings;
        _tileSize = tileSize;
    }

    public bool IsBridgeAtWorld(int worldTileX, int worldTileY) => _buildings.Bridges.IsBridgeAt(worldTileX, worldTileY);

    public float GetMoveSpeedMultiplier(Vector2 worldPosition, uint terrainMask) =>
        TerrainMask.IsWaterBound(terrainMask) ? 1f : this.GetMoveSpeedMultiplier(worldPosition);

    public float GetMoveSpeedMultiplier(Vector2 worldPosition)
    {
        int tx = (int)MathF.Floor(worldPosition.X / _tileSize);
        int ty = (int)MathF.Floor(worldPosition.Y / _tileSize);
        if (_buildings.TryGetStructure(tx, ty, out StructureTile structure) && !structure.IsSolid && structure.MoveSpeedMultiplier > 0f)
        {
            return structure.MoveSpeedMultiplier;
        }

        MapTile tile = _world.PeekTileAtWorld(tx, ty);
        if (tile.Biome == BiomeKind.VolcanicAshland && tile.IsSolid)
        {
            return 0f;
        }

        if (WaterWading.IsWater(tile.Biome))
        {
            // Wading, swimming and diving slow with depth (water.json, ADR-032 D10), blended across tiles.
            return _world.WaterRules.SpeedAtDepth(this.GetWaterDepthAt(worldPosition));
        }

        return tile.MoveSpeedMultiplier;
    }

    public float GetWaterDepthAt(Vector2 worldPosition)
    {
        int tx = (int)MathF.Floor(worldPosition.X / _tileSize);
        int ty = (int)MathF.Floor(worldPosition.Y / _tileSize);
        if (!WaterWading.IsWater(_world.PeekTileAtWorld(tx, ty).Biome) || this.IsBridgeAtWorld(tx, ty))
        {
            return 0f;
        }

        float u = (worldPosition.X / _tileSize) - 0.5f;
        float v = (worldPosition.Y / _tileSize) - 0.5f;
        int x0 = (int)MathF.Floor(u);
        int y0 = (int)MathF.Floor(v);
        float fx = u - x0;
        float fy = v - y0;
        float d00 = WaterDepth.Of(_world.PeekTileAtWorld(x0, y0));
        float d10 = WaterDepth.Of(_world.PeekTileAtWorld(x0 + 1, y0));
        float d01 = WaterDepth.Of(_world.PeekTileAtWorld(x0, y0 + 1));
        float d11 = WaterDepth.Of(_world.PeekTileAtWorld(x0 + 1, y0 + 1));
        float top = d00 + ((d10 - d00) * fx);
        float bottom = d01 + ((d11 - d01) * fx);
        return MathF.Max(top + ((bottom - top) * fy), WaterDepth.MinDepth);
    }

    public WaterDepthTier GetWaterTierAt(Vector2 worldPosition)
    {
        int tx = (int)MathF.Floor(worldPosition.X / _tileSize);
        int ty = (int)MathF.Floor(worldPosition.Y / _tileSize);
        return this.GetWaterTierAt(tx, ty);
    }

    public WaterDepthTier GetWaterTierAt(int tileX, int tileY) =>
        this.IsBridgeAtWorld(tileX, tileY) ? WaterDepthTier.Dry : WaterDepth.TierOf(_world.PeekTileAtWorld(tileX, tileY));

    public SwimState GetSwimStateAt(Vector2 worldPosition) => WaterRules.SwimStateOf(this.GetWaterTierAt(worldPosition));

    public float GetWaterDepth(Vector2 worldPosition)
    {
        int tx = (int)MathF.Floor(worldPosition.X / _tileSize);
        int ty = (int)MathF.Floor(worldPosition.Y / _tileSize);
        if (_world.PeekTileAtWorld(tx, ty).Biome != BiomeKind.ShallowWater ||
            this.IsBridgeAtWorld(tx, ty))
        {
            return 0f;
        }

        const int Reach = 2; // tiles; covers WaterWading.ShoreRampTiles and DeepRampTiles
        float far = Reach * _tileSize;
        float toDry = far;
        float toDeep = far;
        for (int dy = -Reach; dy <= Reach; dy++)
        {
            for (int dx = -Reach; dx <= Reach; dx++)
            {
                if (dx == 0 && dy == 0)
                {
                    continue;
                }

                int nx = tx + dx;
                int ny = ty + dy;
                BiomeKind biome = _world.PeekTileAtWorld(nx, ny).Biome;
                if (biome == BiomeKind.ShallowWater)
                {
                    continue;
                }

                // Distance from the position to the neighbour tile's square.
                float minX = nx * _tileSize;
                float minY = ny * _tileSize;
                float ex = MathF.Max(MathF.Max(minX - worldPosition.X, worldPosition.X - (minX + _tileSize)), 0f);
                float ey = MathF.Max(MathF.Max(minY - worldPosition.Y, worldPosition.Y - (minY + _tileSize)), 0f);
                float dist = MathF.Sqrt((ex * ex) + (ey * ey));
                if (biome == BiomeKind.DeepOcean)
                {
                    toDeep = MathF.Min(toDeep, dist);
                }
                else
                {
                    toDry = MathF.Min(toDry, dist);
                }
            }
        }

        return WaterWading.DepthFromDistances(toDry, toDeep, _tileSize);
    }
}
