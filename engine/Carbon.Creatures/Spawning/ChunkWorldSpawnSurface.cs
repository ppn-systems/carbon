// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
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
    private readonly int _campfireSafeMarginTiles;
    private readonly int _caveExitSafeMarginTiles;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChunkWorldSpawnSurface"/> class.
    /// </summary>
    /// <param name="world">Chunked world map.</param>
    /// <param name="villageSafeMarginTiles">Extra tile margin kept clear around generated villages and shrines.</param>
    /// <param name="campfireSafeMarginTiles">Safe tile radius kept clear around intact campfires.</param>
    /// <param name="caveExitSafeMarginTiles">Safe tile radius kept clear around underground cave exits.</param>
    public ChunkWorldSpawnSurface(
        ChunkWorld2D world,
        int villageSafeMarginTiles = 20,
        int campfireSafeMarginTiles = 10,
        int caveExitSafeMarginTiles = 8)
    {
        ArgumentNullException.ThrowIfNull(world);
        _world = world;
        _villageSafeMarginTiles = Math.Max(0, villageSafeMarginTiles);
        _campfireSafeMarginTiles = Math.Max(0, campfireSafeMarginTiles);
        _caveExitSafeMarginTiles = Math.Max(0, caveExitSafeMarginTiles);
    }

    /// <inheritdoc/>
    public bool TrySampleSpawnBiome(Vector2 worldPosition, out BiomeKind biome) =>
        this.TrySampleGroupBiome(worldPosition, out biome) &&
        !this.IsBlockedByBuilding((int)MathF.Floor(worldPosition.X / _world.TileSize), (int)MathF.Floor(worldPosition.Y / _world.TileSize));

    /// <inheritdoc/>
    public bool TrySampleGroupBiome(Vector2 worldPosition, out BiomeKind biome)
    {
        int tx = (int)MathF.Floor(worldPosition.X / _world.TileSize);
        int ty = (int)MathF.Floor(worldPosition.Y / _world.TileSize);
        MapTile tile = _world.PeekTileAtWorld(tx, ty);
        biome = tile.Biome;
        return !tile.IsSolid &&
               tile.Biome is not (BiomeKind.DeepOcean or BiomeKind.ShallowWater) &&
               !_world.HasSolidPropAt(tx, ty) &&
               !this.IsBlockedByLandmark(tx, ty);
    }

    /// <inheritdoc/>
    public bool TrySampleSpawnWater(Vector2 worldPosition, out WaterDepthTier tier)
    {
        int tx = (int)MathF.Floor(worldPosition.X / _world.TileSize);
        int ty = (int)MathF.Floor(worldPosition.Y / _world.TileSize);
        tier = _world.GetWaterTierAt(worldPosition);
        return tier != WaterDepthTier.Dry &&
               !_world.HasSolidPropAt(tx, ty) &&
               !this.IsBlockedByLandmark(tx, ty) &&
               !this.IsBlockedByBuilding(tx, ty);
    }

    private bool IsBlockedByLandmark(int tx, int ty) =>
        (_world.Generator.Landmarks is { } landmarks && landmarks.IsNearAny(tx, ty, _villageSafeMarginTiles)) ||
        (_caveExitSafeMarginTiles > 0 &&
            _world.Generator.CavePortalKind == StructureKind.CaveExit &&
            _world.Generator.Caves is { } caves &&
            caves.TryGetNearTile(tx, ty, _caveExitSafeMarginTiles, out _));

    private bool IsBlockedByBuilding(int tx, int ty) =>
        _world.Buildings.TryGetStructure(tx, ty, out _) ||
        _world.Buildings.IsRoofedAt(tx, ty) ||
        (_campfireSafeMarginTiles > 0 && _world.Buildings.IsNearCampfire(tx, ty, _campfireSafeMarginTiles));
}
