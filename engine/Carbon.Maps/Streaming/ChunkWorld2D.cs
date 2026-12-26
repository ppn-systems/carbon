// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Navigation;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
using Carbon.Physics.Shapes;
using Carbon.Maps.Streaming.PropEditing;

namespace Carbon.Maps.Streaming;

/// <summary>
/// High-performance chunk-streaming world coordinator managing infinite procedural 2D terrain.
/// Employs Minecraft-style chunk lifecycle management with object pooling to guarantee zero GC allocations during exploration.
/// </summary>
public sealed class ChunkWorld2D : IWorldPhysics2D
{
    private readonly IWorldGenerator _generator;
    private readonly float _tileSize;
    private readonly float _frequency;
    // Serialises chunk creation, eviction and edits. Reads of resident chunks stay lock-free.
    private readonly Lock _gate = new();
    private readonly HashSet<long> _toldByAuthority = [];
    private readonly ChunkDeltaStore _deltas = new();
    private readonly ChunkDeltaRecorder _deltaBridge;
    private readonly BuildingGrid _buildings;
    private readonly SiteBook _siteBook;
    private readonly RecordBook _records;
    private readonly ChunkBuildingImport _buildingImport;
    private readonly ChunkWorldWaterQueries _waterQueries;
    private readonly RayTerrain _rayTerrain;
    private readonly TileWalkabilityGrid _navGrid;
    private readonly CliffSurface _surface;
    private readonly WorldCollision _collision;
    private readonly WorldRaycast _ray;
    private readonly Lazy<(int X, int Y)> _spawn;

    /// <summary>Gets the chunks: which are resident, and the loading of one.</summary>
    public ChunkStreamer Chunks { get; }

    /// <summary>Gets the ground, tile by tile; reading it loads nothing.</summary>
    public TileGround Ground { get; }

    /// <summary>Gets the natural props.</summary>
    public WorldProps Props { get; }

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
    /// Gets or sets the water movement and oxygen rules (<c>water.json</c>, ADR-032). The server and the client set
    /// them from the same synced document, so prediction moves swimmers at the server's speed.
    /// </summary>
    public WaterRules WaterRules
    {
        get => _waterQueries.Rules;
        set => _waterQueries.Rules = value ?? throw new ArgumentNullException(nameof(value));
    }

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
        _deltaBridge = new ChunkDeltaRecorder(_gate, _deltas, this.Chunks);
        _buildings = new BuildingGrid(
            generator.Structures,
            new PieceListeners(_deltaBridge.OnStructureChanged, _deltaBridge.OnStructureConnectivityUpdated, _deltaBridge.OnNoRoofChanged));
        _siteBook = new SiteBook(_deltaBridge.OnConstructionSiteChanged);
        _records = new RecordBook(_deltaBridge.OnStructureRecordChanged, _buildings.Bridges.NoteBeneath);
        _buildingImport = new ChunkBuildingImport(_buildings, _siteBook, _records);
        TakenGround taken = new(_buildings, _siteBook);
        this.Props = new WorldProps(
            _gate,
            this.Chunks,
            new PropStrikes(_gate, _deltas, this.Chunks),
            new PropStateReceiver(_gate, _deltas, this.Chunks, _tileSize),
            new TreeTending(_gate, _deltas, this.Chunks, taken, _tileSize),
            new PropRegrowth(_gate, _deltas, this.Chunks, taken));

        IWorldGenerator genRef = _generator;
        float freqCopy = _frequency;
        _spawn = new Lazy<(int X, int Y)>(
            () => freqCopy == genRef.Settings.Frequency || genRef is not ProceduralWorldGenerator
                ? genRef.SpawnTile
                : SpawnLocator.Locate((ProceduralWorldGenerator)genRef, freqCopy),
            LazyThreadSafetyMode.ExecutionAndPublication);

        this.Ground = new TileGround(this.Chunks, generator, _frequency, _tileSize);
        _surface = new CliffSurface(this.Ground);
        _navGrid = new TileWalkabilityGrid(this.Ground, _buildings, this.Props, _surface);
        _waterQueries = new ChunkWorldWaterQueries(this.Ground, _buildings);
        _collision = new WorldCollision(this.Ground, _buildings, _navGrid, _surface, this.Chunks);
        _ray = new WorldRaycast(this.Chunks, _tileSize);
        _rayTerrain = new RayTerrain(this.Ground, _buildings, this.Props, _surface, _navGrid);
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
    /// Notes that the authority has told what players changed in a chunk, nothing included. A replica's world calls it
    /// after it has imported what was told.
    /// </summary>
    public void NoteAuthorityState(int chunkX, int chunkY)
    {
        lock (_gate)
        {
            _ = _toldByAuthority.Add(Chunk2D.PackKey(chunkX, chunkY));
        }
    }

    /// <summary>
    /// Gets whether <see cref="NoteAuthorityState"/> was told of a chunk. A chunk a replica only generated holds what the
    /// seed makes of it, so an empty tile there does not say that nothing stands on it.
    /// </summary>
    public bool HasAuthorityState(int chunkX, int chunkY)
    {
        lock (_gate)
        {
            return _toldByAuthority.Contains(Chunk2D.PackKey(chunkX, chunkY));
        }
    }

    /// <summary>
    /// Imports a delta loaded from storage or received from the server, replacing any existing one.
    /// When the chunk is resident it is regenerated so the delta takes effect immediately. A delta recorded against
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
    public void UpdateAroundPosition(Vector2 centerWorldPos, int chunkRadius = 4, int evictionRadius = 7, ulong stream = 0)
    {
        float chunkSizeWorld = Chunk2D.Size * _tileSize;
        int centerChunkX = (int)MathF.Floor(centerWorldPos.X / chunkSizeWorld);
        int centerChunkY = (int)MathF.Floor(centerWorldPos.Y / chunkSizeWorld);

        // 0. Start building river regions a little beyond the load radius in the background.
        _generator.PrewarmHydrology(
            (centerChunkX * Chunk2D.Size) + (Chunk2D.Size / 2),
            (centerChunkY * Chunk2D.Size) + (Chunk2D.Size / 2),
            (chunkRadius + 8) * Chunk2D.Size,
            stream);

        // And resolve the landmark sites those chunks will ask for (ADR-114).
        (_generator as ProceduralWorldGenerator)?.PrewarmSites(centerChunkX, centerChunkY, chunkRadius, stream);

        // 1. Load the chunks in range; recycle those far away (their edits stay in the delta store).
        // A chunk another stream (player) still keeps is not evicted by this one.
        this.Chunks.Stream(centerChunkX, centerChunkY, chunkRadius, evictionRadius, stream);
    }

    /// <summary>
    /// Checks whether a player-built wooden bridge spans <paramref name="worldTileX"/>, <paramref name="worldTileY"/> without generating chunks.
    /// </summary>
    public bool IsBridgeAtWorld(int worldTileX, int worldTileY) =>
        _waterQueries.IsBridgeAtWorld(worldTileX, worldTileY);

    /// <inheritdoc/>
    public float GetMoveSpeedMultiplier(Vector2 worldPosition, uint terrainMask) =>
        _waterQueries.GetMoveSpeedMultiplier(worldPosition, terrainMask);

    /// <inheritdoc/>
    public float GetMoveSpeedMultiplier(Vector2 worldPosition) =>
        _waterQueries.GetMoveSpeedMultiplier(worldPosition);

    /// <inheritdoc/>
    public bool FloatsHull(Vector2 worldPosition) => this.GetWaterTierAt(worldPosition) >= WaterDepthTier.Shallow;

    /// <summary>
    /// Gets the water depth (<see cref="WaterDepth"/>) at a position, blended bilinearly between the four nearest tile
    /// centres so it changes smoothly inside a tile. Dry land, bridges and piers report 0. Allocation-free.
    /// </summary>
    /// <param name="worldPosition">Position in world units.</param>
    /// <returns>The depth; 0 out of the water.</returns>
    public float GetWaterDepthAt(Vector2 worldPosition) =>
        _waterQueries.GetWaterDepthAt(worldPosition);

    /// <summary>Gets the depth tier of the water tile under a position: <see cref="WaterDepthTier.Dry"/> on land, bridges and piers.</summary>
    /// <param name="worldPosition">Position in world units.</param>
    /// <returns>The tier.</returns>
    public WaterDepthTier GetWaterTierAt(Vector2 worldPosition) =>
        _waterQueries.GetWaterTierAt(worldPosition);

    /// <summary>Gets the depth tier of a tile: <see cref="WaterDepthTier.Dry"/> on land, bridges and piers.</summary>
    /// <param name="tileX">Tile column.</param>
    /// <param name="tileY">Tile row.</param>
    /// <returns>The tier.</returns>
    public WaterDepthTier GetWaterTierAt(int tileX, int tileY) =>
        _waterQueries.GetWaterTierAt(tileX, tileY);

    /// <summary>Gets how a player moves at a position: walking, wading, swimming or diving (ADR-032 D10).</summary>
    /// <param name="worldPosition">Position in world units.</param>
    /// <returns>The swim state.</returns>
    public SwimState GetSwimStateAt(Vector2 worldPosition) =>
        _waterQueries.GetSwimStateAt(worldPosition);

    /// <summary>
    /// Gets the normalized wading depth of shallow water at <paramref name="worldPosition"/> (see <see cref="WaterWading"/>).
    /// Dry land, bridges and deep (impassable) water all report 0. Allocation-free; reads at most 25 tiles.
    /// </summary>
    /// <param name="worldPosition">Position in world units.</param>
    /// <returns>Depth in [0, 1]: near 0 at the waterline, 1 at full wading depth.</returns>
    public float GetWaterDepth(Vector2 worldPosition) =>
        _waterQueries.GetWaterDepth(worldPosition);

    /// <summary>
    /// Samples the visual/walkable height level at <paramref name="worldPosition"/>, treating 45° chamfer cut-away
    /// triangles as belonging to the lower adjacent terrain height.
    /// </summary>
    public byte SampleSurfaceHeightLevel(Vector2 worldPosition) =>
        _surface.HeightLevelAt(worldPosition);

    /// <inheritdoc/>
    public bool ResolveCircleCollision(ref Vector2 position, float radius, uint terrainMask, out Vector2 pushNormal) =>
        _collision.Resolve(ref position, radius, terrainMask, out pushNormal);

    /// <inheritdoc/>
    public bool RaycastSight(in Ray2D ray, out RaycastHit2D hit) =>
        _ray.Cast(in ray, new SightBarrier(_rayTerrain, in ray), out hit);

    /// <inheritdoc/>
    public bool RaycastWay(in Ray2D ray, uint terrainMask, out RaycastHit2D hit) =>
        _ray.Cast(in ray, new WayBarrier(_rayTerrain, terrainMask), out hit);
}
