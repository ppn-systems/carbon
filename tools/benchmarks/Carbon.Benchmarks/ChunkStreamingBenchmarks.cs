// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using BenchmarkDotNet.Attributes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;

namespace Carbon.Benchmarks;

/// <summary>
/// One player crossing into the next chunk while 200 others keep their chunks resident. Terrain generation is stubbed out,
/// so what is measured is the streamer's own work: loading, the keeper test and eviction.
/// </summary>
[MemoryDiagnoser]
public class ChunkStreamingBenchmarks
{
    private const int Others = 200;
    private const int StripChunks = 40;
    private const float ChunkUnits = Chunk2D.Size * 32f;

    private ChunkWorld2D _world = null!;
    private int _step;

    /// <summary>Spreads the other players over the map and warms the walker's strip.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _world = new ChunkWorld2D(new BlankWorldGenerator(), tileSize: 32f);
        for (int i = 0; i < Others; i++)
        {
            Vector2 position = new(((i % 20 * 8) + 0.5f) * ChunkUnits, ((i / 20 * 8) + 0.5f) * ChunkUnits);
            _world.UpdateAroundPosition(position, chunkRadius: 3, evictionRadius: 8, stream: (ulong)i + 1UL);
        }

        for (int i = 0; i < StripChunks * 2; i++)
        {
            _ = this.CrossOneChunk();
        }
    }

    /// <summary>Loads one column of chunks ahead of the walker and evicts the one left behind.</summary>
    [Benchmark]
    public int CrossOneChunk()
    {
        int along = _step++ % (StripChunks * 2);
        int offset = along < StripChunks ? along : (StripChunks * 2) - along;
        _world.UpdateAroundPosition(new Vector2((offset + 0.5f) * ChunkUnits, -40.5f * ChunkUnits), chunkRadius: 3, evictionRadius: 8, stream: Others + 1UL);
        return _world.LoadedChunkCount;
    }

    private sealed class BlankWorldGenerator : IWorldGenerator
    {
        public ulong Seed => 1UL;

        public WorldGenerationConfig Settings { get; } = new(1UL);

        public StructureCatalog Structures { get; } = StructureCatalog.LoadEmbedded();

        public PointOfInterestResolver? Landmarks => null;

        public CaveEntranceResolver? Caves => null;

        public StructureKind CavePortalKind => StructureKind.None;

        public (int X, int Y) SpawnTile => (0, 0);

        public Chunk2D GenerateChunk(int chunkX, int chunkY, float? frequency = null, float? tileSize = null) => new(chunkX, chunkY);

        public void PopulateChunk(Chunk2D chunk, int chunkX, int chunkY, float? frequency = null, float? tileSize = null) =>
            chunk.Reset(chunkX, chunkY);

        public void PrewarmHydrology(int worldTileX, int worldTileY, int radiusTiles, ulong stream = 0)
        {
        }

        public void ReleaseStream(ulong stream)
        {
        }

        public MapTile SampleTile(int worldX, int worldY, float? frequency = null) => default;

        MapTile ITileSource.SampleTile(int worldX, int worldY) => default;
    }
}
