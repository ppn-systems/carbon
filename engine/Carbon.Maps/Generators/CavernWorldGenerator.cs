// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Caverns.Motherlodes;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;

namespace Carbon.Maps.Generators;

/// <summary>
/// Deterministic subterranean cavern world generator (<c>generatorKind = "cavern"</c>, ADR-076).
/// Pairs 1:1 with the Overworld's <see cref="CaveEntranceResolver"/> using the shared <see cref="Seed"/> and
/// frequency so every surface <c>CaveEntrance</c> opens into an isolated, 100%-connected multi-chamber cavern.
/// </summary>
public sealed class CavernWorldGenerator : IWorldGenerator, ICavernPocketSites, IDeepShaftSites
{
    private const int MaxCachedPockets = 384;

    private static readonly MapTile s_solidBedrock = new(
        BiomeKind.Cavern,
        Elevation: 0.85f,
        Temperature: 0.42f,
        Moisture: 0.50f,
        IsSolid: true,
        Variant: 0,
        HeightLevel: 2);

    private readonly CaveEntranceResolver _caves;

    // The surface this world prepares the rivers of; none when its caves are shared with a world that does so itself.
    private readonly ProceduralWorldGenerator? _surface;
    private readonly Lazy<(int X, int Y)> _spawnTile;
    private readonly ConcurrentDictionary<long, CavernPocketPlan> _pockets = new();
    private readonly ConcurrentQueue<long> _pocketOrder = new();
    private readonly Lock[] _buildLocks = CreateBuildLocks();
    private int _pocketCount;

    /// <summary>Initializes a new instance of the <see cref="CavernWorldGenerator"/> class.</summary>
    public CavernWorldGenerator(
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
            _surface = surface;
            this.Structures = surface.Structures;
            _caves = surface.Caves;
        }

        _spawnTile = this.LazySpawnTile();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CavernWorldGenerator"/> class under a surface its owner keeps, with that
    /// surface's settings and entrances, so that no second surface is built.
    /// </summary>
    public CavernWorldGenerator(ProceduralWorldGenerator surface)
    {
        ArgumentNullException.ThrowIfNull(surface);
        this.Settings = surface.Settings;
        this.Structures = surface.Structures;
        _surface = surface;
        _caves = surface.Caves;
        _spawnTile = this.LazySpawnTile();
    }

    private Lazy<(int X, int Y)> LazySpawnTile() => new(() =>
        _caves.TryFindNearest(0, 0, maxCellRadius: 9, out CaveEntranceSite s) ? s.UndergroundSpawnTile : (0, 0));

    /// <inheritdoc/>
    public ulong Seed => this.Settings.Seed;

    /// <inheritdoc/>
    public WorldGenerationConfig Settings { get; }

    /// <inheritdoc/>
    public StructureCatalog Structures { get; }

    /// <inheritdoc/>
    public PointOfInterestResolver? Landmarks => null;

    /// <summary>Gets the cave entrance resolver shared with the Overworld.</summary>
    internal CaveEntranceResolver Caves => _caves;

    /// <inheritdoc/>
    CaveEntranceResolver? IWorldGenerator.Caves => _caves;

    /// <inheritdoc/>
    public StructureKind CavePortalKind => StructureKind.CaveExit;

    /// <inheritdoc/>
    public int PocketStride => CaveEntranceResolver.CellSize;

    /// <inheritdoc/>
    public (int X, int Y) SpawnTile => _spawnTile.Value;

    /// <inheritdoc/>
    public bool TryGetPocketGrandHall(
        int cellX,
        int cellY,
        out (int TileX, int TileY) bossTile,
        out (int TileX, int TileY) chestTile)
    {
        CavernPocketPlan? pocket = this.TryGetPocket(cellX, cellY);
        if (pocket is not null && pocket.HasGrandHall)
        {
            bossTile = pocket.GrandHallBossTile;
            chestTile = pocket.GrandHallChestTile;
            return true;
        }

        bossTile = default;
        chestTile = default;
        return false;
    }

    /// <inheritdoc/>
    public ReadOnlySpan<(int TileX, int TileY)> MinerCachesOf(int cellX, int cellY) =>
        this.TryGetPocket(cellX, cellY) is { } pocket ? pocket.MinerCaches : default;

    /// <inheritdoc/>
    public MotherlodeSite? MotherlodeOf(int cellX, int cellY) => this.TryGetPocket(cellX, cellY)?.Motherlode;

    /// <inheritdoc/>
    public bool TryGetDeepShaft(int cellX, int cellY, out (int TileX, int TileY) tile)
    {
        (int TileX, int TileY)? shaft = this.TryGetPocket(cellX, cellY)?.DeepShaft;
        tile = shaft.GetValueOrDefault();
        return shaft.HasValue;
    }

    /// <inheritdoc/>
    public HiddenChamberSite? HiddenChamberOf(int cellX, int cellY) => this.TryGetPocket(cellX, cellY)?.HiddenChamber;

    /// <inheritdoc/>
    public void PrewarmHydrology(int worldTileX, int worldTileY, int radiusTiles, ulong stream = 0) =>
        _surface?.PrewarmHydrology(worldTileX, worldTileY, radiusTiles, stream);

    /// <inheritdoc/>
    public void ReleaseStream(ulong stream) =>
        _surface?.ReleaseStream(stream);

    /// <inheritdoc/>
    public MapTile SampleTile(int worldX, int worldY) => this.SampleTile(worldX, worldY, null);

    /// <inheritdoc/>
    public MapTile SampleTile(int worldX, int worldY, float? frequency = null)
    {
        (int cellX, int cellY) = CaveEntranceResolver.CellOfTile(worldX, worldY);
        CavernPocketPlan? pocket = this.TryGetPocket(cellX, cellY);
        if (pocket is not null && pocket.TrySampleTile(worldX, worldY, out MapTile tile))
        {
            return tile;
        }

        return Bedrock(this.Seed, worldX, worldY);
    }

    /// <inheritdoc/>
    public Chunk2D GenerateChunk(int chunkX, int chunkY, float? frequency = null, float? tileSize = null)
    {
        Chunk2D chunk = new(chunkX, chunkY);
        this.PopulateChunk(chunk, chunkX, chunkY, frequency ?? this.Settings.Frequency, tileSize ?? this.Settings.TileSize);
        return chunk;
    }

    /// <inheritdoc/>
    public void PopulateChunk(Chunk2D chunk, int chunkX, int chunkY, float? frequency = null, float? tileSize = null)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        chunk.Reset(chunkX, chunkY);

        int baseTileX = chunkX * Chunk2D.Size;
        int baseTileY = chunkY * Chunk2D.Size;
        (int cellX, int cellY) = CaveEntranceResolver.CellOfTile(baseTileX, baseTileY);
        CavernPocketPlan? pocket = this.TryGetPocket(cellX, cellY);

        if (pocket is null || !pocket.OverlapsChunk(baseTileX, baseTileY))
        {
            for (int ly = 0; ly < Chunk2D.Size; ly++)
            {
                int wy = baseTileY + ly;
                for (int lx = 0; lx < Chunk2D.Size; lx++)
                {
                    int wx = baseTileX + lx;
                    chunk.SetTile(lx, ly, Bedrock(this.Seed, wx, wy));
                }
            }

            return;
        }

        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            int wy = baseTileY + ly;
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                int wx = baseTileX + lx;
                if (pocket.TrySampleTile(wx, wy, out MapTile tile))
                {
                    chunk.SetTile(lx, ly, tile);
                }
                else
                {
                    chunk.SetTile(lx, ly, Bedrock(this.Seed, wx, wy));
                }
            }
        }

        pocket.CopyPropsForChunk(chunk, chunkX, chunkY);
    }

    /// <summary>The solid rock around everything under the ground.</summary>
    internal static MapTile Bedrock(ulong seed, int worldX, int worldY) =>
        s_solidBedrock with { Variant = CavernTileVariant.Of(seed, worldX, worldY) };

    private CavernPocketPlan? TryGetPocket(int cellX, int cellY)
    {
        CaveEntranceSite site = _caves.GetCell(cellX, cellY);
        if (!site.Exists)
        {
            return null;
        }

        long key = ((long)cellX << 32) | (uint)cellY;
        if (_pockets.TryGetValue(key, out CavernPocketPlan? cached))
        {
            return cached;
        }

        Lock striped = _buildLocks[(int)((uint)HashCode.Combine(cellX, cellY) & 31U)];
        lock (striped)
        {
            if (_pockets.TryGetValue(key, out cached))
            {
                return cached;
            }

            this.TrimQueueLocked();
            CavernPocketPlan built = CavernPocketPlan.Build(this.Seed, in site, this.Settings.TileSize, MineCatalog.Shipped);
            if (_pockets.TryAdd(key, built))
            {
                _ = Interlocked.Increment(ref _pocketCount);
                _pocketOrder.Enqueue(key);
            }

            return built;
        }
    }

    private void TrimQueueLocked()
    {
        int guard = 0;
        while (Volatile.Read(ref _pocketCount) >= MaxCachedPockets && guard < 8 && _pocketOrder.TryDequeue(out long oldest))
        {
            guard++;
            if (_pockets.TryRemove(oldest, out _))
            {
                _ = Interlocked.Decrement(ref _pocketCount);
            }
        }
    }

    private static Lock[] CreateBuildLocks()
    {
        Lock[] locks = new Lock[32];
        for (int i = 0; i < locks.Length; i++)
        {
            locks[i] = new Lock();
        }

        return locks;
    }
}
