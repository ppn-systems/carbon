// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Creatures.Spawning;

/// <summary>
/// <see cref="ISpawnSurface"/> backed by a procedural <see cref="ChunkWorld2D"/>: rejects solid tiles, water and solid
/// props using allocation-free tile peeks. Water creatures sample open water instead (ADR-032 D14).
/// </summary>
public sealed class ChunkWorldSpawnSurface : ISpawnSurface
{
    private readonly ChunkWorld2D _world;
    private readonly int _villageSafeMarginTiles;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChunkWorldSpawnSurface"/> class.
    /// </summary>
    /// <param name="world">Chunked world map.</param>
    /// <param name="villageSafeMarginTiles">Extra tile margin kept clear around generated villages and shrines.</param>
    public ChunkWorldSpawnSurface(ChunkWorld2D world, int villageSafeMarginTiles = 20)
    {
        ArgumentNullException.ThrowIfNull(world);
        _world = world;
        _villageSafeMarginTiles = Math.Max(0, villageSafeMarginTiles);
    }

    /// <inheritdoc/>
    public bool TrySampleSpawnBiome(Vector2 worldPosition, out BiomeType biome)
    {
        int tx = (int)MathF.Floor(worldPosition.X / _world.TileSize);
        int ty = (int)MathF.Floor(worldPosition.Y / _world.TileSize);
        MapTile tile = _world.PeekTileAtWorld(tx, ty);
        biome = tile.Biome;
        return !tile.IsSolid &&
               tile.Biome is not (BiomeType.DeepOcean or BiomeType.ShallowWater) &&
               !_world.HasSolidPropAt(tx, ty) &&
               !this.IsBlockedBySettlementOrBuilding(tx, ty);
    }

    /// <inheritdoc/>
    public bool TrySampleSpawnWater(Vector2 worldPosition, out WaterDepthTier tier)
    {
        int tx = (int)MathF.Floor(worldPosition.X / _world.TileSize);
        int ty = (int)MathF.Floor(worldPosition.Y / _world.TileSize);
        tier = _world.GetWaterTierAt(worldPosition);
        return tier != WaterDepthTier.Dry &&
               !_world.HasSolidPropAt(tx, ty) &&
               !this.IsBlockedBySettlementOrBuilding(tx, ty);
    }

    private bool IsBlockedBySettlementOrBuilding(int tx, int ty) =>
        (_world.Generator.Landmarks is { } landmarks && landmarks.IsNearAny(tx, ty, _villageSafeMarginTiles)) ||
        _world.Buildings.TryGetStructure(tx, ty, out _) ||
        _world.Buildings.IsRoofedAt(tx, ty);
}
