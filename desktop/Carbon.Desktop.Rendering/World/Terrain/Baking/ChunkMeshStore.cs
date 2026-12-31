// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Rendering.World.Terrain.Baking;

/// <summary>The baked chunks, each with its waterfalls and shore spots, and their end.</summary>
internal sealed class ChunkMeshStore : IDisposable
{
    private readonly Dictionary<long, BakedChunk> _chunks = new();
    private readonly List<long> _evicted = new();

    /// <summary>Gets whether the chunk has a mesh.</summary>
    public bool Contains(long key) => _chunks.ContainsKey(key);

    /// <summary>Keeps a bake, ending the mesh it replaces.</summary>
    public void Put(long key, in BakedChunk chunk)
    {
        this.Remove(key);
        _chunks[key] = chunk;
    }

    /// <summary>Gets the last bake of a chunk.</summary>
    public bool TryGet(long key, out BakedChunk chunk) => _chunks.TryGetValue(key, out chunk);

    /// <summary>Draws the ground of the chunk's mesh, if it has one.</summary>
    public void DrawGround(long key)
    {
        if (this.TryGet(key, out BakedChunk chunk))
        {
            chunk.Mesh.DrawBase();
        }
    }

    /// <summary>
    /// Draws what stands on the chunk, if it has a mesh; with <paramref name="wideOnly"/>, only if it holds a wide piece.
    /// </summary>
    public void DrawStanding(long key, bool wideOnly)
    {
        if (this.TryGet(key, out BakedChunk chunk) && (!wideOnly || chunk.HoldsWidePiece))
        {
            chunk.Mesh.DrawRaised();
        }
    }

    /// <summary>Gets the shore spots of a chunk (empty until it has been baked).</summary>
    public ReadOnlySpan<ChunkTerrainRenderer.ShoreSpot> GetShoreSpots(long key) =>
        _chunks.TryGetValue(key, out BakedChunk chunk) ? chunk.ShoreSpots : [];

    /// <summary>Gets the waterfall edges of a chunk (empty until it has been baked).</summary>
    public ReadOnlySpan<ChunkTerrainRenderer.WaterfallEdge> GetWaterfalls(long key) =>
        _chunks.TryGetValue(key, out BakedChunk chunk) ? chunk.Waterfalls : [];

    /// <summary>Ends the chunk's mesh, if it has one.</summary>
    public void Remove(long key)
    {
        if (_chunks.Remove(key, out BakedChunk chunk))
        {
            chunk.Mesh.Dispose();
        }
    }

    /// <summary>Ends the meshes farther than <paramref name="radius"/> chunks from a chunk, and names them.</summary>
    public IReadOnlyList<long> EvictBeyond(int centreX, int centreY, int radius)
    {
        _evicted.Clear();
        foreach (long key in _chunks.Keys)
        {
            (int x, int y) = Chunk2D.UnpackKey(key);
            if (Math.Max(Math.Abs(x - centreX), Math.Abs(y - centreY)) > radius)
            {
                _evicted.Add(key);
            }
        }

        for (int i = 0; i < _evicted.Count; i++)
        {
            this.Remove(_evicted[i]);
        }

        return _evicted;
    }

    /// <summary>Ends every mesh.</summary>
    public void Clear()
    {
        foreach (BakedChunk chunk in _chunks.Values)
        {
            chunk.Mesh.Dispose();
        }

        _chunks.Clear();
    }

    /// <inheritdoc/>
    public void Dispose() => this.Clear();
}
