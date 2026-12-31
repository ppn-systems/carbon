// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Building;

/// <summary>
/// The pieces of a world by tile, how many there are, and the cells that ever held one. A
/// <see cref="BuildingGrid"/> writes it, and so does <see cref="ChunkBuildingImport"/> when a delta is applied; the
/// joints, the roofs and the decks read it. Zero heap allocations in queries. Movement asks for every tile it touches and
/// most hold nothing, so a tile far from anything built is answered without a lookup.
/// </summary>
internal sealed class PieceStore
{
    private readonly ConcurrentDictionary<(int X, int Y), StructureTile> _pieces = new();
    private readonly ConcurrentDictionary<(int X, int Y), byte> _cells = new();
    private readonly BuiltCells _built = new();
    private int _count;

    /// <summary>Gets the number of tiles with a piece.</summary>
    public int Count => Volatile.Read(ref _count);

    /// <summary>Gets the pieces and their tiles.</summary>
    public IEnumerable<KeyValuePair<(int X, int Y), StructureTile>> All => _pieces;

    public bool TryGet(int worldTileX, int worldTileY, out StructureTile piece)
    {
        if (!_built.MayHold(worldTileX >> BuildingGrid.LayoutCellShift, worldTileY >> BuildingGrid.LayoutCellShift))
        {
            piece = StructureTile.Empty;
            return false;
        }

        return _pieces.TryGetValue((worldTileX, worldTileY), out piece);
    }

    /// <summary>Gets whether the piece on the tile bars the way.</summary>
    public bool IsSolidAt(int worldTileX, int worldTileY) =>
        this.TryGet(worldTileX, worldTileY, out StructureTile piece) && piece.IsSolid;

    /// <summary>Gets whether the piece on the tile is a wall or a door that still stands.</summary>
    public bool IsRoomBoundaryAt(int worldTileX, int worldTileY) =>
        this.TryGet(worldTileX, worldTileY, out StructureTile piece) && piece.ClosesRoom();

    public bool HasPiecesInCell(int cellX, int cellY) => _cells.ContainsKey((cellX, cellY));

    public bool HasPiecesInChunk(int chunkX, int chunkY)
    {
        const int cellsPerSide = Chunk2D.Size >> BuildingGrid.LayoutCellShift;
        for (int cellY = chunkY * cellsPerSide; cellY < (chunkY + 1) * cellsPerSide; cellY++)
        {
            for (int cellX = chunkX * cellsPerSide; cellX < (chunkX + 1) * cellsPerSide; cellX++)
            {
                if (this.HasPiecesInCell(cellX, cellY))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Adds or replaces the piece of a tile.</summary>
    public void Set(int worldTileX, int worldTileY, in StructureTile piece)
    {
        // Before the piece is there to be found.
        _built.Note(worldTileX >> BuildingGrid.LayoutCellShift, worldTileY >> BuildingGrid.LayoutCellShift);
        if (_pieces.TryAdd((worldTileX, worldTileY), piece))
        {
            _ = Interlocked.Increment(ref _count);
        }
        else
        {
            _pieces[(worldTileX, worldTileY)] = piece;
        }

        _cells[(worldTileX >> BuildingGrid.LayoutCellShift, worldTileY >> BuildingGrid.LayoutCellShift)] = 1;
    }

    /// <summary>Makes the tile hold this piece; nothing when it is empty.</summary>
    public void Put(int worldTileX, int worldTileY, in StructureTile piece)
    {
        if (piece.IsOccupied)
        {
            this.Set(worldTileX, worldTileY, in piece);
        }
        else
        {
            _ = this.Remove(worldTileX, worldTileY);
        }
    }

    public bool Remove(int worldTileX, int worldTileY)
    {
        if (!_pieces.TryRemove((worldTileX, worldTileY), out _))
        {
            return false;
        }

        _ = Interlocked.Decrement(ref _count);
        return true;
    }
}
