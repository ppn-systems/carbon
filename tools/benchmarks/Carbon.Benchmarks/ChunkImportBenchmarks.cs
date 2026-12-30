// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using BenchmarkDotNet.Attributes;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.Rendering.World.Terrain.Baking;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;

namespace Carbon.Benchmarks;

/// <summary>
/// The client taking in the server's changes of a resident chunk: felled props, with and without houses on the chunk. The
/// bake is what a frame then does for a changed chunk it shows.
/// </summary>
[MemoryDiagnoser]
public class ChunkImportBenchmarks
{
    private const int Felled = 20;

    private readonly ChunkGeometryBaker _baker = new();
    private readonly ChunkMeshBuilder _builder = new();
    private VectorArtLibrary _art = null!;
    private ChunkWorld2D _world = null!;
    private ChunkDelta _delta = null!;
    private int _chunkX;
    private int _chunkY;

    /// <summary>Gets or sets whether the change holds nine houses as well.</summary>
    [Params(false, true)]
    public bool Buildings { get; set; }

    /// <summary>Records the change and warms the pool.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _art = VectorArtLibrary.LoadOrDefault() ?? throw new InvalidOperationException("The art was not found.");
        (ChunkWorld2D world, Chunk2D chunk) = this.Buildings ? BenchmarkWorlds.Village() : BenchmarkWorlds.OpenLand();
        (_world, _chunkX, _chunkY) = (world, chunk.ChunkX, chunk.ChunkY);
        if (!world.TryGetDelta(_chunkX, _chunkY, out ChunkDelta? delta) || delta is null)
        {
            delta = new ChunkDelta(_chunkX, _chunkY);
        }

        for (int i = 0; i < chunk.Props.Count && i < Felled; i++)
        {
            MapProp prop = chunk.Props[i];
            delta.Props.SetPropState(
                prop.LocalTileX, prop.LocalTileY, prop.Destructibility.ApplyDamage(float.MaxValue), 0UL, default);
        }

        _delta = delta;
        _ = this.Import();
    }

    /// <summary>Imports the change into the resident chunk.</summary>
    [Benchmark]
    public bool Import() => _world.ImportDelta(_delta);

    /// <summary>Imports the change and bakes the chunk again.</summary>
    [Benchmark]
    public int ImportAndBake()
    {
        _ = _world.ImportDelta(_delta);
        _ = _world.Chunks.TryGet(_chunkX, _chunkY, out Chunk2D? chunk);
        _builder.Clear();
        _baker.Bake(_builder, chunk!, _world, _art);
        return _builder.VertexCount;
    }
}
