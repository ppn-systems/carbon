// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.World.Terrain.Baking;

/// <summary>Turns a chunk into a mesh on the graphics card: the geometry, then its upload.</summary>
internal sealed class ChunkMeshBaker(IGraphicsDevice device, IVectorArtLibrary? art)
{
    private readonly IGraphicsDevice _device = device ?? throw new ArgumentNullException(nameof(device));
    private readonly ChunkMeshBuilder _builder = new();
    private readonly ChunkGeometryBaker _geometry = new();

    /// <summary>Gets or sets whether seams get patches and plants.</summary>
    public bool DrawsSeamDetail
    {
        get => _geometry.DrawsSeamDetail;
        set => _geometry.DrawsSeamDetail = value;
    }

    /// <summary>Gets the vertices of the last bake.</summary>
    public int VertexCount { get; private set; }

    /// <summary>See <see cref="ChunkGeometryBaker.Prepare"/>.</summary>
    public bool Prepare(Chunk2D chunk, ChunkWorld2D world, Func<bool> hasTime) => _geometry.Prepare(chunk, world, hasTime);

    /// <summary>Bakes one chunk of a world, in the buffers of <paramref name="replaced"/> when they are large enough.</summary>
    public BakedChunk Bake(Chunk2D chunk, ChunkWorld2D world, ChunkMesh2D? replaced = null)
    {
        _builder.Clear();
        _geometry.Bake(_builder, chunk, world, art);
        chunk.GetBounds(world.TileSize, out float minX, out float minY, out float maxX, out float maxY);
        RectangleF bounds = new(minX, minY, maxX - minX, maxY - minY);
        this.VertexCount = _builder.VertexCount; // Build empties the builder.
        return new BakedChunk(_builder.Build(_device, bounds, replaced), [.. _geometry.Waterfalls], [.. _geometry.ShoreSpots], _geometry.HoldsWidePiece);
    }
}
