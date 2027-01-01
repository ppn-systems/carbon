// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using BenchmarkDotNet.Attributes;
using Carbon.App.Rendering.World.Terrain;
using Carbon.App.Rendering.World.Terrain.Baking;
using Carbon.App.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Testing;

namespace Carbon.Benchmarks;

/// <summary>
/// What baking one terrain chunk costs the client's frame: the geometry alone, and a changed chunk baked again as the
/// renderer does it. The GL has no driver behind it, so the upload itself costs nothing.
/// </summary>
[MemoryDiagnoser]
public class ChunkBakeBenchmarks : IDisposable
{
    private readonly ChunkMeshBuilder _builder = new();
    private readonly ChunkGeometryBaker _geometry = new();
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private VectorArtLibrary _art = null!;
    private ChunkWorld2D _world = null!;
    private Chunk2D _chunk = null!;
    private ChunkTerrainRenderer _renderer = null!;
    private RectangleF _view;

    /// <summary>The ground of the chunk.</summary>
    [Params("OpenLand", "ShoreWithCliffs", "Village")]
    public string Land { get; set; } = "OpenLand";

    /// <summary>Loads the art and the world, and bakes what surrounds the chunk.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _art = VectorArtLibrary.LoadOrDefault(BenchmarkResources.Roots()) ?? throw new InvalidOperationException("The art was not found.");
        (_world, _chunk) = this.Land switch
        {
            "OpenLand" => BenchmarkWorlds.OpenLand(),
            "ShoreWithCliffs" => BenchmarkWorlds.ShoreWithCliffs(),
            _ => BenchmarkWorlds.Village(),
        };
        float span = Chunk2D.Size * _world.TileSize;
        _view = new RectangleF((_chunk.ChunkX + 0.4f) * span, (_chunk.ChunkY + 0.4f) * span, 0.2f * span, 0.2f * span);
        _renderer = new ChunkTerrainRenderer(_device, _art);
        for (int frame = 0; frame < 500; frame++)
        {
            _renderer.Prepare(_world, in _view);
        }
    }

    /// <summary>The vertices and indices of the chunk.</summary>
    [Benchmark]
    public int Geometry()
    {
        _builder.Clear();
        _geometry.Bake(_builder, _chunk, _world, _art);
        return _builder.VertexCount;
    }

    /// <summary>A tile of the chunk changed: the next frame bakes it and replaces its mesh.</summary>
    [Benchmark]
    public void Rebake()
    {
        _renderer.InvalidateMesh(_chunk.ChunkX, _chunk.ChunkY, ownTile: true);
        _renderer.Prepare(_world, in _view);
    }

    /// <summary>Frees the meshes and the device.</summary>
    [GlobalCleanup]
    public void Dispose()
    {
        this.Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Frees the meshes and the device when <paramref name="disposing"/>.</summary>
    /// <param name="disposing">Whether managed objects are freed.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _renderer?.Dispose();
            _device.Dispose();
        }
    }
}
