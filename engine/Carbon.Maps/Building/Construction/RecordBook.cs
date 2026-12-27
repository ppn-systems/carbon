// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;

namespace Carbon.Maps.Building.Construction;

/// <summary>
/// Who owns each tile of the completed structures of a world, and which anchors each player owns. When owned by a
/// <see cref="Streaming.ChunkWorld2D"/> every change is mirrored into the chunk delta so it is persisted and synced like
/// <see cref="BuildingGrid"/> structures (ADR-001). Not thread-safe: mutate under the world lock.
/// </summary>
public sealed class RecordBook
{
    private readonly Dictionary<(int X, int Y), StructureRecord> _records = new();
    private readonly Dictionary<ulong, HashSet<(int X, int Y)>> _anchorsByOwner = new();
    private readonly ChunkTally _tally = new();
    private readonly Action<int, int, StructureRecord?>? _onChanged;
    private readonly Action<int, int, StructureKind>? _onFloorBeneathChanged;

    /// <summary>Initializes a book nothing outside follows.</summary>
    public RecordBook()
    {
    }

    internal RecordBook(Action<int, int, StructureRecord?> onChanged, Action<int, int, StructureKind> onFloorBeneathChanged)
    {
        _onChanged = onChanged;
        _onFloorBeneathChanged = onFloorBeneathChanged;
    }

    /// <summary>Gets the number of tiles carrying a structure record.</summary>
    internal int Count => _records.Count;

    /// <summary>Gets whether the completed structure on a tile was built by <paramref name="ownerId"/>.</summary>
    public bool IsOwnedBy(int worldTileX, int worldTileY, ulong ownerId) =>
        this.TryGetRecord(worldTileX, worldTileY, out StructureRecord record) && record.OwnerId == ownerId;

    /// <summary>Gets the ownership record of a completed structure tile.</summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <param name="record">The record.</param>
    /// <returns><c>true</c> when the tile has a record.</returns>
    public bool TryGetRecord(int worldTileX, int worldTileY, out StructureRecord record) =>
        _records.TryGetValue((worldTileX, worldTileY), out record);

    /// <summary>
    /// Finds the intact structure anchor owned by <paramref name="ownerId"/> matching <paramref name="kind"/> that has the
    /// lowest row and, in that row, the lowest column, whatever order the structures were built or loaded in (ADR-139).
    /// Caller must hold the world lock.
    /// </summary>
    /// <param name="ownerId">Owner player or faction identifier.</param>
    /// <param name="buildings">Building grid used to verify the structure is still occupied and intact.</param>
    /// <param name="kind">Target structure kind.</param>
    /// <param name="tileX">Resolved anchor world tile X.</param>
    /// <param name="tileY">Resolved anchor world tile Y.</param>
    /// <returns><see langword="true"/> when a matching intact structure anchor was found.</returns>
    public bool TryFindLowestOwnedAnchor(ulong ownerId, BuildingGrid buildings, StructureKind kind, out int tileX, out int tileY)
    {
        ArgumentNullException.ThrowIfNull(buildings);
        return this.Search(ownerId, buildings, kind, results: null, out tileX, out tileY);
    }

    /// <summary>
    /// Appends all intact structure anchors owned by <paramref name="ownerId"/> matching <paramref name="kind"/> to <paramref name="results"/>.
    /// Caller must hold the world lock.
    /// </summary>
    /// <param name="ownerId">Owner player or faction identifier.</param>
    /// <param name="buildings">Building grid used to verify each structure is still occupied and intact.</param>
    /// <param name="kind">Target structure kind.</param>
    /// <param name="results">Destination list receiving matching anchor coordinates.</param>
    public void CollectOwnedAnchors(ulong ownerId, BuildingGrid buildings, StructureKind kind, List<(int TileX, int TileY)> results)
    {
        ArgumentNullException.ThrowIfNull(buildings);
        ArgumentNullException.ThrowIfNull(results);

        _ = this.Search(ownerId, buildings, kind, results, out _, out _);
    }

    internal void SetRecord(int worldTileX, int worldTileY, StructureRecord record)
    {
        this.Keep(worldTileX, worldTileY, record);
        _onChanged?.Invoke(worldTileX, worldTileY, record);
    }

    internal void RemoveRecord(int worldTileX, int worldTileY)
    {
        if (this.Drop(worldTileX, worldTileY))
        {
            _onChanged?.Invoke(worldTileX, worldTileY, null);
        }
    }

    // Replaces the records located in a chunk with those of a delta; only the floors beneath are told.
    internal void ApplyChunk(int chunkX, int chunkY, IReadOnlyDictionary<int, StructureRecord> records)
    {
        if (records.Count == 0 && !_tally.Holds(chunkX, chunkY))
        {
            return;
        }

        int baseX = chunkX * Chunk2D.Size;
        int baseY = chunkY * Chunk2D.Size;
        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                if (records.TryGetValue((ly * Chunk2D.Size) + lx, out StructureRecord record))
                {
                    this.Keep(baseX + lx, baseY + ly, record);
                }
                else
                {
                    _ = this.Drop(baseX + lx, baseY + ly);
                }
            }
        }
    }

    // Walks the owner's anchors once: the intact ones of the kind go to "results", and the lowest of them is answered.
    private bool Search(
        ulong ownerId, BuildingGrid buildings, StructureKind kind, List<(int TileX, int TileY)>? results, out int tileX, out int tileY)
    {
        tileX = 0;
        tileY = 0;
        if (!_anchorsByOwner.TryGetValue(ownerId, out HashSet<(int X, int Y)>? anchors))
        {
            return false;
        }

        bool found = false;
        foreach ((int x, int y) in anchors)
        {
            if (!buildings.TryGetStructure(x, y, out StructureTile structure) || !structure.IsOccupied || structure.IsDestroyed ||
                structure.Type != kind)
            {
                continue;
            }

            results?.Add((x, y));
            if (!found || y < tileY || (y == tileY && x < tileX))
            {
                tileX = x;
                tileY = y;
                found = true;
            }
        }

        return found;
    }

    private void Keep(int worldTileX, int worldTileY, StructureRecord record)
    {
        (int X, int Y) key = (worldTileX, worldTileY);
        if (_records.TryGetValue(key, out StructureRecord previous))
        {
            this.UntrackAnchor(key, previous);
        }
        else
        {
            _tally.Count(worldTileX, worldTileY, 1);
        }

        _records[key] = record;
        _onFloorBeneathChanged?.Invoke(worldTileX, worldTileY, record.FloorBeneath);
        if (IsIndexedAnchor(in record))
        {
            if (!_anchorsByOwner.TryGetValue(record.OwnerId, out HashSet<(int X, int Y)>? anchors))
            {
                anchors = [];
                _anchorsByOwner[record.OwnerId] = anchors;
            }

            _ = anchors.Add(key);
        }
    }

    private bool Drop(int worldTileX, int worldTileY)
    {
        (int X, int Y) key = (worldTileX, worldTileY);
        if (!_records.Remove(key, out StructureRecord previous))
        {
            return false;
        }

        _tally.Count(worldTileX, worldTileY, -1);
        this.UntrackAnchor(key, previous);
        _onFloorBeneathChanged?.Invoke(worldTileX, worldTileY, StructureKind.None);
        return true;
    }

    private void UntrackAnchor((int X, int Y) key, in StructureRecord record)
    {
        if (!IsIndexedAnchor(in record))
        {
            return;
        }

        if (_anchorsByOwner.TryGetValue(record.OwnerId, out HashSet<(int X, int Y)>? anchors))
        {
            _ = anchors.Remove(key);
            if (anchors.Count == 0)
            {
                _ = _anchorsByOwner.Remove(record.OwnerId);
            }
        }
    }

    private static bool IsIndexedAnchor(in StructureRecord record) =>
        record.AnchorOffsetX == 0 &&
        record.AnchorOffsetY == 0 &&
        record.OwnerId != 0UL &&
        !StructureOwners.IsFaction(record.OwnerId);
}
