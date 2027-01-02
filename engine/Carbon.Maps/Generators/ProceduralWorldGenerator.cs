// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators.Stages;
using Carbon.Maps.Hydrology.Rivers;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Balloons;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Landmarks.Places;

namespace Carbon.Maps.Generators;

/// <summary>
/// High-performance deterministic procedural world generator.
/// Synthesizes continuous multi-layered coherent noise fields (Elevation, Temperature, Moisture, Hydrology)
/// with domain warping to produce massive macro-continental 10-biome landscapes.
/// </summary>
public sealed class ProceduralWorldGenerator : IAheadGenerator, IWildBalloonSites, IOutpostSites, IPlaceWorld
{
    /// <summary>
    /// Version of the generation algorithm, sent to clients in <c>SelectCharacterReply.GeneratorVersion</c>.
    /// Bump it whenever any change alters generated output (the golden-hash test fails), so a client running
    /// a different generator refuses to play instead of silently desyncing.
    /// </summary>
    public const ushort GeneratorVersion = 5;

    /// <summary>
    /// Default macro-scale spatial frequency producing expansive continental biomes (wavelength ~1250 tiles).
    /// </summary>
    public const float DefaultFrequency = 0.0008f;

    /// <summary>The shipped catalog, for generators built without one (tools and tests).</summary>
    private static readonly Lazy<StructureCatalog> s_shippedStructures = new(StructureCatalog.LoadEmbedded);

    [ThreadStatic]
    private static TileSample[]? s_chunkSamples;

    private readonly ulong _seed;
    private readonly RiverNetwork _rivers;
    private readonly PointOfInterestResolver _landmarks;
    private readonly CaveEntranceResolver _caves;
    private readonly WildBalloonResolver _balloons;
    private readonly OutpostResolver _outposts;
    private readonly PlaceSites[] _places;
    private readonly SitePrewarmer _sites;
    private readonly Lazy<(int X, int Y)> _spawn;
    private readonly ITileStage[] _tileStages;
    private readonly IChunkStage[] _chunkStages;

    /// <summary>
    /// Gets the deterministic generation seed.
    /// </summary>
    public ulong Seed => _seed;

    /// <summary>Gets the world settings (seed, frequency, tile size).</summary>
    public WorldGenerationConfig Settings { get; }

    /// <summary>
    /// Gets the building catalog (<c>structures.json</c>) village planning sizes furniture with. The server passes the one it
    /// loaded and the client its synced copy, so both lay villages out identically.
    /// </summary>
    public StructureCatalog Structures { get; }

    /// <summary>Gets the resolver that places villages and shrines.</summary>
    public PointOfInterestResolver Landmarks => _landmarks;

    /// <summary>Gets the resolver that places Overworld cave entrances (ADR-076).</summary>
    public CaveEntranceResolver Caves => _caves;

    /// <inheritdoc/>
    CaveEntranceResolver? IWorldGenerator.Caves => _caves;

    /// <inheritdoc/>
    public WildBalloonResolver Balloons => _balloons;

    /// <inheritdoc/>
    public OutpostResolver Outposts => _outposts;

    /// <inheritdoc/>
    public IReadOnlyList<PlaceSites> Places => _places;

    /// <inheritdoc/>
    public StructureKind CavePortalKind => StructureKind.CaveEntrance;

    /// <summary>Gets the world spawn tile: the nearest dry LushPlains tile to the origin.</summary>
    public (int X, int Y) SpawnTile => _spawn.Value;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProceduralWorldGenerator"/> class with the standard
    /// pipeline: Elevation → Climate → Hydrology → Biome per tile, then Landmarks → Props → Spawn clearing
    /// per chunk.
    /// </summary>
    /// <param name="seed">64-bit deterministic world seed (default frequency and tile size).</param>
    /// <param name="extraTileStages">Optional tile stages run after the biome stage (e.g. local overrides).</param>
    /// <param name="extraChunkStages">Optional chunk stages run after props (e.g. caves, ore bodies). Give each its own
    /// seed so it never disturbs the existing stages.</param>
    /// <param name="structures">Building catalog for village planning; the shipped one when <see langword="null"/>.</param>
    public ProceduralWorldGenerator(
        ulong seed,
        IReadOnlyList<ITileStage>? extraTileStages = null,
        IReadOnlyList<IChunkStage>? extraChunkStages = null,
        StructureCatalog? structures = null)
        : this(new WorldGenerationConfig(seed), extraTileStages, extraChunkStages, structures)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProceduralWorldGenerator"/> class from world settings
    /// (as sent to clients in <c>SelectCharacterReply</c>).
    /// </summary>
    /// <param name="settings">World settings.</param>
    /// <param name="extraTileStages">Optional tile stages run after the biome stage.</param>
    /// <param name="extraChunkStages">Optional chunk stages run after props.</param>
    /// <param name="structures">Building catalog for village planning; the shipped one when <see langword="null"/>.</param>
    public ProceduralWorldGenerator(
        WorldGenerationConfig settings,
        IReadOnlyList<ITileStage>? extraTileStages = null,
        IReadOnlyList<IChunkStage>? extraChunkStages = null,
        StructureCatalog? structures = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Validate();
        this.Settings = settings;
        this.Structures = structures ?? s_shippedStructures.Value;
        ulong seed = settings.Seed;
        _seed = seed;
        ElevationStage elevation = new(seed, settings.Frequency);
        _rivers = new RiverNetwork(seed, elevation);
        _landmarks = new PointOfInterestResolver(seed, this, _rivers, this.Structures);
        _caves = new CaveEntranceResolver(seed, this, _rivers, _landmarks);
        _spawn = new Lazy<(int X, int Y)>(() => SpawnLocator.Locate(this, settings.Frequency));
        _balloons = new WildBalloonResolver(seed, this, _rivers, _landmarks, _caves, _spawn);
        _outposts = new OutpostResolver(seed, this, _rivers, _landmarks, _caves, _balloons, _spawn);
        PlaceNeighbours neighbours = new(_landmarks, _caves, _balloons, _outposts, _spawn);
        InnSites inns = new(seed, this, _rivers, neighbours, this.Structures);
        LighthouseSites lighthouses = new(seed, this, _rivers, neighbours, inns);
        SeaSites wrecks = new(seed, this, PlaceKind.Shipwreck, neighbours, others: null);
        _places =
        [
            inns, lighthouses, new SpringSites(seed, this, _rivers, neighbours, inns, lighthouses),
            wrecks, new SeaSites(seed, this, PlaceKind.SunkenTemple, neighbours, wrecks),
        ];
        _sites = new SitePrewarmer(_landmarks, _caves, _balloons, _outposts, _places);

        List<ITileStage> tileStages = [elevation, new ClimateStage(seed), new HydrologyStage(seed, _rivers), new BiomeStage(seed)];
        if (extraTileStages != null)
        {
            tileStages.AddRange(extraTileStages);
        }

        List<IChunkStage> chunkStages =
        [
            new LandmarkStage(_landmarks),
            new PropStage(seed, _landmarks, elevation, _caves, _balloons, _outposts, _places),
            new SpawnClearingStage(_spawn),
        ];
        if (extraChunkStages != null)
        {
            chunkStages.AddRange(extraChunkStages);
        }

        _tileStages = [.. tileStages];
        _chunkStages = [.. chunkStages];
    }

    /// <summary>
    /// Generates a single 32x32 world chunk at the given chunk grid coordinates.
    /// Seamlessly continuous across chunk boundaries with natural flora and prop placement.
    /// </summary>
    /// <param name="chunkX">Chunk horizontal coordinate.</param>
    /// <param name="chunkY">Chunk vertical coordinate.</param>
    /// <param name="frequency">Spatial frequency scale of terrain features (default: the world settings).</param>
    /// <param name="tileSize">Physical dimension of each tile in world units.</param>
    /// <returns>Populated <see cref="Chunk2D"/>.</returns>
    public Chunk2D GenerateChunk(
        int chunkX,
        int chunkY,
        float? frequency = null,
        float? tileSize = null)
    {
        Chunk2D chunk = new(chunkX, chunkY);
        this.PopulateChunk(chunk, chunkX, chunkY, frequency ?? this.Settings.Frequency, tileSize ?? this.Settings.TileSize);
        return chunk;
    }

    /// <summary>
    /// Populates an existing (or recycled) chunk instance at the specified chunk grid coordinates.
    /// Zero allocation when used with chunk pooling.
    /// </summary>
    public void PopulateChunk(
        Chunk2D chunk,
        int chunkX,
        int chunkY,
        float? frequency = null,
        float? tileSize = null)
    {
        ArgumentNullException.ThrowIfNull(chunk, nameof(chunk));

        chunk.Reset(chunkX, chunkY);
        float freq = frequency ?? this.Settings.Frequency;
        float size = tileSize ?? this.Settings.TileSize;

        // Terrain first, for the whole chunk, then the chunk stages decorate it from the same samples.
        TileSample[] samples = s_chunkSamples ??= new TileSample[Chunk2D.Size * Chunk2D.Size];
        int startX = chunkX * Chunk2D.Size;
        int startY = chunkY * Chunk2D.Size;
        for (int localY = 0; localY < Chunk2D.Size; localY++)
        {
            for (int localX = 0; localX < Chunk2D.Size; localX++)
            {
                ref TileSample sample = ref samples[(localY * Chunk2D.Size) + localX];
                this.Synthesize(ref sample, startX + localX, startY + localY, freq);
                chunk.SetTile(localX, localY, sample.Tile);
            }
        }

        ChunkContext context = new(chunkX, chunkY, size, samples);
        for (int i = 0; i < _chunkStages.Length; i++)
        {
            _chunkStages[i].Populate(chunk, context);
        }
    }

    /// <summary>
    /// Computes the width-scaled distance from a tile to the nearest river or lake (≤ 2.2 is water).
    /// Rivers come from <see cref="RiverNetwork"/>: they spring in the highlands, run down the steepest
    /// descent of the terrain, merge where they meet and end in the sea or in a lake.
    /// </summary>
    /// <param name="worldX">World tile X.</param>
    /// <param name="worldY">World tile Y.</param>
    /// <returns>Width-scaled distance to the nearest river or lake.</returns>
    internal float GetRiverDistance(int worldX, int worldY) => _rivers.GetDistance(worldX, worldY);

    /// <summary>Gets the river network (tests: region builds and cache state).</summary>
    internal RiverNetwork Rivers => _rivers;

    /// <summary>
    /// Builds the river regions around a point on the thread pool ahead of time, so streaming chunks in
    /// does not stall on a region build (~0.3 s each). Safe to call every frame.
    /// </summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <param name="radiusTiles">Radius in tiles.</param>
    /// <param name="stream">Who is streaming (one per player on the server); its regions stay cached while it is near them.</param>
    public void PrewarmHydrology(int worldTileX, int worldTileY, int radiusTiles, ulong stream = 0) =>
        _rivers.Prewarm(worldTileX, worldTileY, radiusTiles, stream);

    /// <summary>Gets or sets whether sites are resolved ahead of the players (ADR-114; tests turn it off).</summary>
    internal bool PrewarmsSites { get; set; } = true;

    /// <summary>Gets the background site resolver (tests).</summary>
    internal SitePrewarmer Sites => _sites;

    // ADR-114 D1: resolve what the chunks about to load around a centre will ask for, on the thread pool.
    internal void PrewarmSites(int centerChunkX, int centerChunkY, int chunkRadius, ulong stream)
    {
        if (this.PrewarmsSites)
        {
            _sites.Request(centerChunkX, centerChunkY, chunkRadius, stream);
        }
    }

    /// <summary>Runs work that only samples this world on the background workers of ADR-114. Dropped once they are stopped.</summary>
    /// <param name="work">The work. It takes no world lock.</param>
    internal void RunAhead(Action work) => _sites.Run(work);

    void IAheadGenerator.PrewarmSites(int centerChunkX, int centerChunkY, int chunkRadius, ulong stream) =>
        this.PrewarmSites(centerChunkX, centerChunkY, chunkRadius, stream);

    void IAheadGenerator.RunAhead(Action work) => this.RunAhead(work);

    /// <summary>Releases what <paramref name="stream"/> kept cached or wanted planned (the player left).</summary>
    /// <param name="stream">The stream passed to <see cref="PrewarmHydrology"/>.</param>
    public void ReleaseStream(ulong stream)
    {
        _sites.Release(stream);
        _rivers.ReleaseStream(stream);
    }

    /// <summary>Stops the generator's background site and river builds on shutdown.</summary>
    /// <param name="timeout">How long to wait for running builds.</param>
    /// <returns><see langword="true"/> if every build finished within <paramref name="timeout"/>.</returns>
    public bool StopBackgroundBuilds(TimeSpan timeout)
    {
        // Sites first stop taking work; stopping the rivers then ends the region build a site job may be waiting in.
        _sites.Stop();
        long started = Stopwatch.GetTimestamp();
        bool rivers = _rivers.StopBackgroundBuilds(timeout);
        TimeSpan left = timeout - Stopwatch.GetElapsedTime(started);
        return _sites.WaitIdle(left > TimeSpan.Zero ? left : TimeSpan.Zero) && rivers;
    }

    /// <summary>
    /// Samples a single map tile at world tile coordinates with continuous multi-scale coherent noise.
    /// </summary>
    /// <param name="worldX">World X tile coordinate.</param>
    /// <param name="worldY">World Y tile coordinate.</param>
    /// <param name="frequency">Spatial frequency scale.</param>
    /// <returns>Evaluated <see cref="MapTile"/>.</returns>
    public MapTile SampleTile(int worldX, int worldY, float? frequency = null)
    {
        TileSample sample = default;
        this.Synthesize(ref sample, worldX, worldY, frequency ?? this.Settings.Frequency);
        return sample.Tile;
    }

    // The tile without river shaping: cheap enough to scan thousands of tiles, as no river region is built. Below sea
    // level is shallow water, however far from the coast.
    internal MapTile SampleClimateTile(int worldX, int worldY)
    {
        TileSample sample = default;
        sample.WorldX = worldX;
        sample.WorldY = worldY;
        sample.Fx = worldX * this.Settings.Frequency;
        sample.Fy = worldY * this.Settings.Frequency;
        for (int i = 0; i < _tileStages.Length; i++)
        {
            if (_tileStages[i] is HydrologyStage)
            {
                if (sample.Elevation < WorldConstants.SeaLevel)
                {
                    return new MapTile(BiomeKind.ShallowWater, sample.Elevation, sample.Temperature, Moisture: 0.85f, IsSolid: false, 0, 0);
                }
            }
            else if (!_tileStages[i].Apply(ref sample))
            {
                break;
            }
        }

        return sample.Tile;
    }

    // The biome without river shaping.
    internal BiomeKind SampleClimateBiome(int worldX, int worldY) => this.SampleClimateTile(worldX, worldY).Biome;

    /// <inheritdoc/>
    MapTile ITileSource.SampleTile(int worldX, int worldY) => this.SampleTile(worldX, worldY);

    private void Synthesize(ref TileSample sample, int worldX, int worldY, float frequency)
    {
        sample = default;
        sample.WorldX = worldX;
        sample.WorldY = worldY;
        sample.Fx = worldX * frequency;
        sample.Fy = worldY * frequency;
        for (int i = 0; i < _tileStages.Length; i++)
        {
            if (!_tileStages[i].Apply(ref sample))
            {
                break;
            }
        }
    }
}
