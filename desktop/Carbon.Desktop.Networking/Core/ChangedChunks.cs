// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Networking.Core;

/// <summary>
/// The chunks that have to be drawn again since the renderer last asked, each listed once: whole chunks, map pictures,
/// terrain meshes and drawn tiles. The drains take the world lock; every other member runs under it.
/// </summary>
/// <param name="gate">The world lock.</param>
internal sealed class ChangedChunks(Lock gate) : IChunkChanges
{
    private readonly Lock _gate = gate ?? throw new ArgumentNullException(nameof(gate));
    private readonly List<(int ChunkX, int ChunkY)> _whole = new(16);
    private readonly List<(int ChunkX, int ChunkY)> _maps = new(16);
    private readonly List<(int ChunkX, int ChunkY)> _meshes = new(16);
    private readonly List<(int ChunkX, int ChunkY)> _tiles = new(4);

    /// <summary>Gets the chunks that arrived or changed whole: their maps and the terrain around them are rebuilt.</summary>
    public IReadOnlyList<(int ChunkX, int ChunkY)> Whole => _whole;

    /// <summary>Gets the chunks whose map picture a live change altered.</summary>
    public IReadOnlyList<(int ChunkX, int ChunkY)> Maps => _maps;

    /// <summary>Gets the chunks whose terrain mesh, and no other, a live change altered.</summary>
    public IReadOnlyList<(int ChunkX, int ChunkY)> Meshes => _meshes;

    /// <summary>Gets those of <see cref="Meshes"/> in which a drawn tile itself changed.</summary>
    public IReadOnlyList<(int ChunkX, int ChunkY)> Tiles => _tiles;

    public void AddWhole(int chunkX, int chunkY) => Add(_whole, chunkX, chunkY);

    public void AddMap(int chunkX, int chunkY) => Add(_maps, chunkX, chunkY);

    /// <summary>Queues the maps of the chunks a tile and its neighbours are in.</summary>
    public void QueueMapAround(int tileX, int tileY) => AddAround(_maps, tileX, tileY, 1);

    /// <summary>Queues the meshes of the chunks within <paramref name="reach"/> tiles of a tile.</summary>
    public void QueueMeshesAround(int tileX, int tileY, int reach) => AddAround(_meshes, tileX, tileY, reach);

    /// <summary>Queues the chunk of a drawn tile that changed.</summary>
    public void QueueTile(int tileX, int tileY) => AddAround(_tiles, tileX, tileY, 0);

    /// <inheritdoc/>
    public void DrainDirtyChunks(List<(int ChunkX, int ChunkY)> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        lock (_gate)
        {
            Drain(_whole, destination);
        }
    }

    /// <inheritdoc/>
    public void DrainChangedChunks(
        List<(int ChunkX, int ChunkY)> maps, List<(int ChunkX, int ChunkY)> meshes, List<(int ChunkX, int ChunkY)> tiles)
    {
        ArgumentNullException.ThrowIfNull(maps);
        ArgumentNullException.ThrowIfNull(meshes);
        ArgumentNullException.ThrowIfNull(tiles);
        lock (_gate)
        {
            Drain(_maps, maps);
            Drain(_meshes, meshes);
            Drain(_tiles, tiles);
        }
    }

    /// <summary>Forgets everything queued: the world it was for is being left.</summary>
    public void Clear()
    {
        _whole.Clear();
        _maps.Clear();
        _meshes.Clear();
        _tiles.Clear();
    }

    private static void Drain(List<(int ChunkX, int ChunkY)> source, List<(int ChunkX, int ChunkY)> destination)
    {
        for (int i = 0; i < source.Count; i++)
        {
            destination.Add(source[i]);
        }

        source.Clear();
    }

    private static void AddAround(List<(int ChunkX, int ChunkY)> chunks, int tileX, int tileY, int reach)
    {
        for (int cy = Chunk2D.ToChunkCoord(tileY - reach); cy <= Chunk2D.ToChunkCoord(tileY + reach); cy++)
        {
            for (int cx = Chunk2D.ToChunkCoord(tileX - reach); cx <= Chunk2D.ToChunkCoord(tileX + reach); cx++)
            {
                Add(chunks, cx, cy);
            }
        }
    }

    private static void Add(List<(int ChunkX, int ChunkY)> chunks, int chunkX, int chunkY)
    {
        if (!chunks.Contains((chunkX, chunkY)))
        {
            chunks.Add((chunkX, chunkY));
        }
    }
}
