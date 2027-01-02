// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Underworld;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Outposts;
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
    private readonly int _caveExitSafeMarginTiles;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChunkWorldSpawnSurface"/> class.
    /// </summary>
    /// <param name="world">Chunked world map.</param>
    /// <param name="villageSafeMarginTiles">Extra tile margin kept clear around generated villages and shrines.</param>
    /// <param name="caveExitSafeMarginTiles">Safe tile radius kept clear around underground cave exits.</param>
    public ChunkWorldSpawnSurface(
        ChunkWorld2D world,
        int villageSafeMarginTiles = 20,
        int caveExitSafeMarginTiles = 8)
    {
        ArgumentNullException.ThrowIfNull(world);
        _world = world;
        _villageSafeMarginTiles = Math.Max(0, villageSafeMarginTiles);
        _caveExitSafeMarginTiles = Math.Max(0, caveExitSafeMarginTiles);
    }

    /// <inheritdoc/>
    public bool TrySampleSpawnBiome(Vector2 worldPosition, out BiomeKind biome) =>
        this.TrySampleGroupBiome(worldPosition, out biome) &&
        !this.IsBlockedByBuilding(TileSpace.TileOf(worldPosition.X, _world.TileSize), TileSpace.TileOf(worldPosition.Y, _world.TileSize));

    /// <inheritdoc/>
    public bool TrySampleGroupBiome(Vector2 worldPosition, out BiomeKind biome)
    {
        (int tx, int ty) = TileSpace.TileOf(worldPosition, _world.TileSize);
        MapTile tile = _world.Ground.PeekTile(tx, ty);
        biome = tile.Biome;
        return tile.IsDryGround &&
               !_world.Props.HasSolidPropAt(tx, ty) &&
               !this.IsBlockedByLandmark(tx, ty);
    }

    /// <inheritdoc/>
    public MineKind MineAt(Vector2 worldPosition) => _world.Generator.Caves?.MineOfTile(
        TileSpace.TileOf(worldPosition.X, _world.TileSize), TileSpace.TileOf(worldPosition.Y, _world.TileSize)) ?? MineKind.Stone;

    /// <inheritdoc/>
    public bool TrySampleSpawnWater(Vector2 worldPosition, out WaterDepthTier tier)
    {
        (int tx, int ty) = TileSpace.TileOf(worldPosition, _world.TileSize);
        tier = _world.Water.GetWaterTierAt(worldPosition);
        return tier != WaterDepthTier.Dry &&
               !_world.Props.HasSolidPropAt(tx, ty) &&
               !this.IsBlockedByLandmark(tx, ty) &&
               !this.IsBlockedByBuilding(tx, ty);
    }

    /// <inheritdoc/>
    public bool TrySampleSpawnLava(Vector2 worldPosition, int shoreTiles)
    {
        (int tx, int ty) = TileSpace.TileOf(worldPosition, _world.TileSize);
        // The lakes of the monsters are those of the Sea of Fire; the pools of the other lands have none of their own.
        if (!this.IsLava(tx, ty) || _world.Ground.PeekTile(tx, ty).Biome != BiomeKind.SeaOfFire || this.IsBlockedByLandmark(tx, ty))
        {
            return false;
        }

        for (int y = ty - shoreTiles; y <= ty + shoreTiles; y++)
        {
            for (int x = tx - shoreTiles; x <= tx + shoreTiles; x++)
            {
                if (!this.IsLava(x, y) || _world.Props.HasSolidPropAt(x, y) || this.IsBlockedByBuilding(x, y))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private bool IsLava(int tx, int ty)
    {
        MapTile tile = _world.Ground.PeekTile(tx, ty);
        return tile.IsLava;
    }

    private bool IsBlockedByLandmark(int tx, int ty) =>
        (_world.Generator.Landmarks is { } landmarks && landmarks.IsNearAny(tx, ty, _villageSafeMarginTiles)) ||
        (_world.Generator is IOutpostSites { Outposts: { } outposts } && outposts.IsGround(tx, ty)) ||
        (_caveExitSafeMarginTiles > 0 &&
            _world.Generator.CavePortalKind == StructureKind.CaveExit &&
            _world.Generator.Caves is { } caves &&
            caves.TryGetNearTile(tx, ty, _caveExitSafeMarginTiles, out _)) ||
        this.IsNearShaft(tx, ty);

    // A shaft is as safe to come up at as the ladder.
    private bool IsNearShaft(int tx, int ty)
    {
        if (_caveExitSafeMarginTiles <= 0 || _world.Generator is not IDeepShaftSites shafts)
        {
            return false;
        }

        (int cellX, int cellY) = CaveEntranceResolver.CellOfTile(tx, ty);
        if (!shafts.TryGetDeepShaft(cellX, cellY, out (int TileX, int TileY) way))
        {
            return false;
        }

        long dx = tx - way.TileX;
        long dy = ty - way.TileY;
        return (dx * dx) + (dy * dy) <= (long)_caveExitSafeMarginTiles * _caveExitSafeMarginTiles;
    }

    private bool IsBlockedByBuilding(int tx, int ty) =>
        _world.Buildings.TryGetStructure(tx, ty, out _) ||
        _world.Buildings.Roofs.IsRoofedAt(tx, ty) ||
        _world.Buildings.Lights.IsInLight(tx, ty) ||
        this.IsWithinRuinWalls(tx, ty);

    // A ruin's floor is bare of structures, and nothing is born on it all the same.
    private bool IsWithinRuinWalls(int tx, int ty)
    {
        if (_world.Generator is not IPlaceWorld { Places: { } places })
        {
            return false;
        }

        for (int i = 0; i < places.Count; i++)
        {
            if (places[i] is UnderworldYardSites ruins && ruins.IsWithinWalls(tx, ty))
            {
                return true;
            }
        }

        return false;
    }
}
