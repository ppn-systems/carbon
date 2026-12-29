// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Navigation;
using Carbon.Maps.Streaming.PropEditing;

namespace Carbon.Maps.Streaming;

/// <summary>
/// High-performance chunk-streaming world coordinator managing infinite procedural 2D terrain.
/// Employs Minecraft-style chunk lifecycle management with object pooling to guarantee zero GC allocations during exploration.
/// </summary>
public sealed class ChunkWorld2D
{
    private readonly IWorldGenerator _generator;
    private readonly float _tileSize;
    private readonly float _frequency;
    // Serialises chunk creation, eviction and edits. Reads of resident chunks stay lock-free.
    private readonly Lock _gate = new();
    private readonly ChunkDeltaStore _deltas = new();
    private readonly ChunkDeltaRecorder _deltaBridge;
    private readonly BuildingGrid _buildings;
    private readonly SiteBook _siteBook;
    private readonly RecordBook _records;
    private readonly ChunkBuildingImport _buildingImport;
    private readonly TileWalkabilityGrid _navGrid;
    private readonly Lazy<(int X, int Y)> _spawn;

    /// <summary>Gets the chunks: which are resident, and the loading of one.</summary>
    public ChunkStreamer Chunks { get; }

    /// <summary>Gets the ground, tile by tile; reading it loads nothing.</summary>
    public TileGround Ground { get; }

    /// <summary>Gets the water: depth, swimming and the rules for both.</summary>
    public WorldWater Water { get; }

    /// <summary>Gets the heights bodies stand on.</summary>
    public CliffSurface Surface { get; }

    /// <summary>Gets the world as bodies and rays meet it: what the simulation and the fights are given.</summary>
    public WorldPhysics Physics { get; }

    /// <summary>Gets what a hand reaches in this world (ADR-174).</summary>
    public HandRule Hand { get; }

    /// <summary>Gets which chunks the authority has told of (a replica's world).</summary>
    public ToldChunks Told { get; } = new();

    /// <summary>Gets the natural props: what stands on a tile.</summary>
    public WorldProps Props { get; }

    /// <summary>Gets the changing of the natural props.</summary>
    public PropEdits PropEdits { get; }

    /// <summary>
    /// Gets the spatial building grid managing constructed structures, connected walls, and doors.
    /// </summary>
    public BuildingGrid Buildings => _buildings;

    /// <summary>Gets the construction sites (blueprints / frames), mirrored into chunk deltas.</summary>
    public SiteBook SiteBook => _siteBook;

    /// <summary>Gets the ownership records of completed structures, mirrored into chunk deltas.</summary>
    public RecordBook Records => _records;

    /// <summary>
    /// Gets the spatial navigation grid managing terrain walkability, pathfinding traversal costs, and cliffs.
    /// </summary>
    public TileWalkabilityGrid NavGrid => _navGrid;

    /// <summary>
    /// Gets the deterministic generator powering world synthesis.
    /// </summary>
    public IWorldGenerator Generator => _generator;

    /// <summary>Gets the lock guarding chunk and delta changes (tests: background builds never take it, ADR-045 D9).</summary>
    internal Lock Gate => _gate;

    /// <summary>
    /// Gets the physical dimension of each tile in world units.
    /// </summary>
    public float TileSize => _tileSize;

    /// <summary>
    /// Gets the world spawn coordinate vector located on safe, natural starter land.
    /// </summary>
    public Vector2 SpawnWorldPosition
    {
        get
        {
            (int sx, int sy) = _spawn.Value;
            return new Vector2((sx * _tileSize) + (_tileSize * 0.5f), (sy * _tileSize) + (_tileSize * 0.5f));
        }
    }

    /// <summary>
    /// Gets the world spawn coordinate in tile units.
    /// </summary>
    public (int X, int Y) SpawnTile => _spawn.Value;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChunkWorld2D"/> class.
    /// Automatically locates a natural safe starter location within a grand LushPlains biome.
    /// </summary>
    /// <param name="generator">The terrain generator.</param>
    /// <param name="tileSize">Physical dimension of each tile (default: the generator's settings).</param>
    /// <param name="frequency">Macro spatial noise frequency (default: the generator's settings).</param>
    public ChunkWorld2D(IWorldGenerator generator, float? tileSize = null, float? frequency = null)
    {
        _generator = generator ?? throw new ArgumentNullException(nameof(generator));
        _tileSize = tileSize ?? generator.Settings.TileSize;
        _frequency = frequency ?? generator.Settings.Frequency;
        this.Chunks = new ChunkStreamer(generator, _deltas, _gate, _frequency, _tileSize);
        this.Ground = new TileGround(this.Chunks, generator, _frequency, _tileSize);
        _deltaBridge = new ChunkDeltaRecorder(_gate, _deltas, this.Chunks);
        _buildings = new BuildingGrid(
            generator.Structures,
            new PieceListeners(_deltaBridge.OnStructureChanged, _deltaBridge.OnStructureConnectivityUpdated, _deltaBridge.OnNoRoofChanged));
        _siteBook = new SiteBook(_deltaBridge.OnConstructionSiteChanged);
        _records = new RecordBook(_deltaBridge.OnStructureRecordChanged, _buildings.Bridges.NoteBeneath);
        _buildingImport = new ChunkBuildingImport(_buildings, _siteBook, _records);
        TakenGround taken = new(_buildings.Pieces, _siteBook);
        this.Props = new WorldProps(_gate, this.Chunks);
        this.PropEdits = new PropEdits(
            new PropStrikes(_gate, _deltas, this.Chunks),
            new PropStateReceiver(_gate, _deltas, this.Chunks, _tileSize),
            new TreeTending(_gate, _deltas, this.Chunks, taken, this.Ground),
            new PropRegrowth(_gate, _deltas, this.Chunks, taken),
            new PropRestoring(_gate, _deltas, this.Chunks, taken));

        IWorldGenerator genRef = _generator;
        float freqCopy = _frequency;
        _spawn = new Lazy<(int X, int Y)>(
            () => freqCopy == genRef.Settings.Frequency || genRef is not ProceduralWorldGenerator
                ? genRef.SpawnTile
                : SpawnLocator.Locate((ProceduralWorldGenerator)genRef, freqCopy),
            LazyThreadSafetyMode.ExecutionAndPublication);

        this.Surface = new CliffSurface(this.Ground);
        _navGrid = new TileWalkabilityGrid(this.Ground, _buildings.Pieces, _buildings.Bridges, this.Props, this.Surface);
        this.Water = new WorldWater(this.Ground, _buildings.Bridges);
        RayTerrain rays = new(this.Ground, _buildings.Pieces, _buildings.Bridges, this.Props, this.Surface, _navGrid);
        WorldRaycast walk = new(this.Chunks, _tileSize);
        this.Hand = new HandRule(rays, walk);
        this.Physics = new WorldPhysics(
            new WorldCollision(this.Ground, _buildings.Pieces, _buildings.Bridges, _navGrid, this.Surface, this.Chunks),
            walk,
            new TerrainSpeed(this.Ground, _buildings.Pieces, this.Water),
            this.Water,
            rays);
    }

    /// <summary>
    /// Gets a zero-allocation read-only span of recorded changes of every chunk that has been edited, loaded or not.
    /// </summary>
    public ReadOnlySpan<ChunkDelta> Deltas => _deltas.All;

    /// <summary>
    /// Gets the recorded changes of one chunk.
    /// </summary>
    /// <param name="chunkX">Chunk X coordinate.</param>
    /// <param name="chunkY">Chunk Y coordinate.</param>
    /// <param name="delta">The delta, when the chunk has been edited.</param>
    /// <returns><c>true</c> when the chunk has a delta.</returns>
    public bool TryGetDelta(int chunkX, int chunkY, out ChunkDelta? delta) =>
        _deltas.TryGet(chunkX, chunkY, out delta);

    /// <summary>
    /// Imports a delta loaded from storage or received from the server, replacing any existing one.
    /// When the chunk is resident it is replaced, without generating it, so the delta takes effect immediately. A delta recorded against
    /// another generator version would edit a different terrain, so it is ignored and the chunk stays as the seed
    /// makes it (ADR-119).
    /// </summary>
    /// <param name="delta">The delta to import.</param>
    /// <returns><see langword="false"/> when the delta is of another generator version.</returns>
    public bool ImportDelta(ChunkDelta delta)
    {
        ArgumentNullException.ThrowIfNull(delta);

        if (delta.GeneratorVersion != ProceduralWorldGenerator.GeneratorVersion)
        {
            return false;
        }

        lock (_gate)
        {
            _deltas.Set(delta);
            _buildingImport.Apply(delta.ChunkX, delta.ChunkY, delta.Buildings);
            this.Chunks.RebuildIfResident(delta.ChunkX, delta.ChunkY);
        }

        return true;
    }

    /// <summary>Gets whether the banner that stood on the tile has fallen (ADR-205 D7), loaded or not.</summary>
    public bool HasFallen(int tileX, int tileY)
    {
        (int cx, int cy, int lx, int ly) = ChunkTile.Of(tileX, tileY);
        lock (_gate)
        {
            return _deltas.TryGet(cx, cy, out ChunkDelta? delta) && delta is not null && delta.Buildings.HasFallen(lx, ly);
        }
    }

    /// <summary>Keeps that the banner on the tile has fallen (ADR-205 D7).</summary>
    public void MarkFallen(int tileX, int tileY)
    {
        (int cx, int cy, int lx, int ly) = ChunkTile.Of(tileX, tileY);
        lock (_gate)
        {
            _deltas.GetOrAdd(cx, cy).Buildings.SetFallen(lx, ly);
        }
    }

    /// <summary>Releases what <paramref name="stream"/> kept cached or resident (a player left the world).</summary>
    /// <param name="stream">The stream passed to <see cref="UpdateAroundPosition"/>.</param>
    public void ReleaseStream(ulong stream)
    {
        this.Chunks.Release(stream);
        _generator.ReleaseStream(stream);
    }

    /// <summary>
    /// Streams and loads all chunks within <paramref name="chunkRadius"/> around the target world position,
    /// recycling chunks farther than <paramref name="evictionRadius"/> back into the pool, unless another
    /// <paramref name="stream"/> (player) still keeps them within its own eviction radius.
    /// </summary>
    /// <param name="centerWorldPos">Target center world coordinates (e.g. camera or player).</param>
    /// <param name="chunkRadius">Active load radius in chunks (e.g. 4 chunks = 9x9 active grid).</param>
    /// <param name="evictionRadius">Distance in chunks beyond which inactive chunks are recycled into the pool (e.g. 7 chunks).</param>
    /// <param name="stream">Who is streaming: one per player on the server (its connection), 0 on the client.</param>
    /// <param name="fillRadius">
    /// The radius the caller goes on to load by itself, when larger than <paramref name="chunkRadius"/>. A named stream,
    /// or one that gives this, has the chunks one beyond made ahead (ADR-214).
    /// </param>
    public void UpdateAroundPosition(
        Vector2 centerWorldPos, int chunkRadius = 4, int evictionRadius = 7, ulong stream = 0, int fillRadius = 0)
    {
        float chunkSizeWorld = Chunk2D.Size * _tileSize;
        int reach = Math.Max(chunkRadius, fillRadius);
        int centerChunkX = (int)MathF.Floor(centerWorldPos.X / chunkSizeWorld);
        int centerChunkY = (int)MathF.Floor(centerWorldPos.Y / chunkSizeWorld);

        // 0. Start building river regions a little beyond the load radius in the background.
        _generator.PrewarmHydrology(
            (centerChunkX * Chunk2D.Size) + (Chunk2D.Size / 2),
            (centerChunkY * Chunk2D.Size) + (Chunk2D.Size / 2),
            (chunkRadius + 8) * Chunk2D.Size,
            stream);

        // And resolve the landmark sites those chunks will ask for (ADR-114).
        (_generator as ProceduralWorldGenerator)?.PrewarmSites(centerChunkX, centerChunkY, reach, stream);

        // 1. Load the chunks in range; recycle those far away (their edits stay in the delta store).
        // A chunk another stream (player) still keeps is not evicted by this one.
        this.Chunks.Stream(centerChunkX, centerChunkY, chunkRadius, evictionRadius, stream);

        // 2. Have the chunks the next step needs made in the background. A one-off call names no stream and fills
        // nothing further, so it has nothing made ahead.
        if (stream != 0 || fillRadius > 0)
        {
            this.Chunks.Ahead?.Request(stream, centerChunkX, centerChunkY, reach + 1);
        }
    }

    /// <summary>Drops what is made ahead and stops the generator's background builds, once nothing streams this world.</summary>
    /// <param name="timeout">How long to wait for running builds.</param>
    /// <returns><see langword="true"/> if every build finished within <paramref name="timeout"/>.</returns>
    public bool StopBackgroundBuilds(TimeSpan timeout)
    {
        this.Chunks.Ahead?.Stop();
        return (_generator as ProceduralWorldGenerator)?.StopBackgroundBuilds(timeout) ?? true;
    }
}
