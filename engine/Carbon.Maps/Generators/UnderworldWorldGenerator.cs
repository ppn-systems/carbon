// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Underworld;

namespace Carbon.Maps.Generators;

/// <summary>
/// The land under the mines (<c>generatorKind = "underworld"</c>, ADR-227 D5): one land without an edge, with the seed, tile
/// size and frequency of the surface, so that a tile of it lies under the same tile. Its ground is a function of seed, tile
/// and the small record of the tile's cell, which its workers make ahead of the walkers.
/// </summary>
public sealed class UnderworldWorldGenerator : IAheadGenerator, IDeepShaftSites, IPlaceWorld
{
    private const float ShallowDepth = 0.03f;
    private const float DeepDepth = 0.12f;

    private readonly CaveEntranceResolver _caves;

    // The kept surface of a client, whose rivers its entrances are judged over; none where another world prepares them.
    private readonly ProceduralWorldGenerator? _surface;
    private readonly DeepShaftResolver _shafts;
    private readonly UnderworldCellResolver _cells;
    private readonly UnderworldGround _ground;
    private readonly UnderworldPrewarmer _prewarmer;
    private readonly Lazy<(int X, int Y)> _spawnTile;

    /// <summary>Initializes a new instance of the <see cref="UnderworldWorldGenerator"/> class.</summary>
    public UnderworldWorldGenerator(
        ulong seed,
        float frequency = ProceduralWorldGenerator.DefaultFrequency,
        float tileSize = 32f,
        StructureCatalog? structures = null,
        CaveEntranceResolver? caves = null)
    {
        WorldGenerationConfig settings = new(seed, frequency, tileSize);
        settings.Validate();
        this.Settings = settings;
        if (caves is not null)
        {
            this.Structures = structures ?? StructureCatalog.LoadEmbedded();
            _caves = caves;
        }
        else
        {
            ProceduralWorldGenerator surface = new(settings, structures: structures);
            this.Structures = surface.Structures;
            _caves = surface.Caves;
        }

        (_shafts, _cells, this.Lairs, _ground, _prewarmer) = Below(settings, _caves);
        _spawnTile = this.LazySpawnTile();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="UnderworldWorldGenerator"/> class under a surface its owner keeps, with
    /// that surface's settings and entrances, so that no second surface is built.
    /// </summary>
    public UnderworldWorldGenerator(ProceduralWorldGenerator surface)
    {
        ArgumentNullException.ThrowIfNull(surface);
        this.Settings = surface.Settings;
        this.Structures = surface.Structures;
        _surface = surface;
        _caves = surface.Caves;
        (_shafts, _cells, this.Lairs, _ground, _prewarmer) = Below(surface.Settings, _caves);
        _spawnTile = this.LazySpawnTile();
    }

    private static (DeepShaftResolver, UnderworldCellResolver, UnderworldLairs, UnderworldGround, UnderworldPrewarmer) Below(
        WorldGenerationConfig settings, CaveEntranceResolver caves)
    {
        ulong seed = settings.Seed;
        float tileSize = settings.TileSize;
        DeepShaftResolver shafts = new(caves, site => DeepShaftSurvey.Of(seed, in site, tileSize, MineCatalog.Shipped));
        UnderworldCellResolver cells = new(seed, shafts);
        UnderworldLairs lairs = new(seed, caves, shafts, cells);
        UnderworldGround ground = new(seed, cells, lairs);
        return (shafts, cells, lairs, ground, new UnderworldPrewarmer(cells, ground.Ruins));
    }

    /// <summary>Gets where the keeper of the Root Fire lairs.</summary>
    public UnderworldLairs Lairs { get; }

    /// <inheritdoc/>
    public ulong Seed => this.Settings.Seed;

    /// <inheritdoc/>
    public WorldGenerationConfig Settings { get; }

    /// <inheritdoc/>
    public StructureCatalog Structures { get; }

    /// <inheritdoc/>
    public PointOfInterestResolver? Landmarks => null;

    /// <inheritdoc/>
    public IReadOnlyList<PlaceSites> Places => _ground.Ruins;

    /// <inheritdoc/>
    CaveEntranceResolver? IWorldGenerator.Caves => _caves;

    /// <inheritdoc/>
    public StructureKind CavePortalKind => StructureKind.DeepAscent;

    /// <summary>Gets the foot of the shaft of the mine nearest the origin, and the hub there when no mine is near.</summary>
    public (int X, int Y) SpawnTile => _spawnTile.Value;

    /// <summary>Gets what makes the cells ahead (tests).</summary>
    internal UnderworldPrewarmer Prewarmer => _prewarmer;

    /// <summary>Gets the cells (tests).</summary>
    internal UnderworldCellResolver Cells => _cells;

    /// <summary>Gets the region a tile lies in, also where the tile is water or lava.</summary>
    /// <returns>One of the four regions of ADR-227 D6.</returns>
    public BiomeKind RegionAt(int worldX, int worldY) => BiomeOf(_ground.Regions.RegionAt(worldX, worldY));

    /// <summary>Gets the tile of the ascent of the mine of a cell.</summary>
    /// <returns><see langword="false"/> for a cell without a mine.</returns>
    public bool TryGetDeepShaft(int cellX, int cellY, out (int TileX, int TileY) tile)
    {
        DeepShaftSite shaft = _shafts.GetCell(cellX, cellY);
        tile = (shaft.TileX, shaft.TileY);
        return shaft.Exists;
    }

    /// <inheritdoc/>
    public MapTile SampleTile(int worldX, int worldY) => this.TileOf(worldX, worldY, _ground.SampleTile(worldX, worldY));

    /// <inheritdoc/>
    public MapTile SampleTile(int worldX, int worldY, float? frequency = null) => this.SampleTile(worldX, worldY);

    /// <inheritdoc/>
    public Chunk2D GenerateChunk(int chunkX, int chunkY, float? frequency = null, float? tileSize = null)
    {
        Chunk2D chunk = new(chunkX, chunkY);
        this.PopulateChunk(chunk, chunkX, chunkY, frequency, tileSize);
        return chunk;
    }

    /// <inheritdoc/>
    public void PopulateChunk(Chunk2D chunk, int chunkX, int chunkY, float? frequency = null, float? tileSize = null)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        chunk.Reset(chunkX, chunkY);
        int baseX = chunkX * Chunk2D.Size;
        int baseY = chunkY * Chunk2D.Size;
        float size = tileSize ?? this.Settings.TileSize;
        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            int y = baseY + ly;
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                int x = baseX + lx;
                UnderworldTile ground = _ground.SampleTile(x, y, out bool keptBare);
                chunk.SetTile(lx, ly, this.TileOf(x, y, ground));
                if (!keptBare &&
                    (UnderworldVeins.TryPlace(this.Seed, x, y, in ground, size, out MapProp prop) ||
                        UnderworldScatter.TryPlace(this.Seed, x, y, in ground, size, _ground, out prop)))
                {
                    chunk.Props.Add(prop);
                }
            }
        }
    }

    /// <inheritdoc/>
    public void PrewarmHydrology(int worldTileX, int worldTileY, int radiusTiles, ulong stream = 0) =>
        _surface?.PrewarmHydrology(worldTileX, worldTileY, radiusTiles, stream);

    /// <inheritdoc/>
    public void ReleaseStream(ulong stream)
    {
        _prewarmer.Release(stream);
        _surface?.ReleaseStream(stream);
    }

    void IAheadGenerator.PrewarmSites(int centerChunkX, int centerChunkY, int chunkRadius, ulong stream) =>
        _prewarmer.Request(centerChunkX, centerChunkY, chunkRadius, stream);

    void IAheadGenerator.RunAhead(Action work) => _prewarmer.Run(work);

    bool IAheadGenerator.StopBackgroundBuilds(TimeSpan timeout) => _prewarmer.Stop(timeout);

    private Lazy<(int X, int Y)> LazySpawnTile() => new(() =>
    {
        if (_caves.TryFindNearest(0, 0, maxCellRadius: 9, out CaveEntranceSite site) &&
            this.TryGetDeepShaft(site.CellX, site.CellY, out (int TileX, int TileY) shaft))
        {
            return (shaft.TileX, shaft.TileY + 1);
        }

        UnderworldCell origin = _cells.GetCell(0, 0);
        return (origin.HubX, origin.HubY);
    });

    private static BiomeKind BiomeOf(UnderworldRegion region) => region switch
    {
        UnderworldRegion.GlowcapForest => BiomeKind.GlowcapForest,
        UnderworldRegion.SunlessShore => BiomeKind.SunlessShore,
        UnderworldRegion.CrystalForest => BiomeKind.CrystalForest,
        UnderworldRegion.SeaOfFire => BiomeKind.SeaOfFire,
        _ => BiomeKind.GlowcapForest,
    };

    private MapTile TileOf(int worldX, int worldY, UnderworldTile ground)
    {
        byte variant = CavernTileVariant.Of(this.Seed, worldX, worldY);
        if (ground.Soil is UnderworldSoil.ShallowWater or UnderworldSoil.DeepWater)
        {
            float depth = ground.Soil == UnderworldSoil.DeepWater ? DeepDepth : ShallowDepth;
            BiomeKind water = WaterDepth.BiomeFor(WaterDepth.TierOf(depth));
            return new MapTile(
                water, WaterDepth.ToElevation(depth), Temperature: 0.42f, Moisture: 0.85f, BiomeProperties.Get(water).IsSolid, variant);
        }

        BiomeKind biome = BiomeOf(ground.Region);
        float temperature = ground.Region == UnderworldRegion.SeaOfFire ? 0.85f : 0.42f;
        return new MapTile(
            biome, Elevation: 0.5f, temperature, Moisture: 0.5f, ground.IsSolid, variant, ground.HeightLevel);
    }
}
