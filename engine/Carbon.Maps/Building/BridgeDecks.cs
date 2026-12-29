// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Concurrent;
using System.Threading;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>
/// Where a <see cref="BuildingGrid"/> carries a bridge deck, which movement crosses whatever the ground below is: the
/// bridge is the piece on the tile, or the floor the piece stands on. Safe to ask from any thread.
/// </summary>
public sealed class BridgeDecks
{
    private readonly ConcurrentDictionary<(int X, int Y), byte> _beneath = new();
    private readonly PieceStore _pieces;
    private readonly StructureCatalog _catalog;
    private int _beneathCount;

    internal BridgeDecks(PieceStore pieces, StructureCatalog catalog)
    {
        _pieces = pieces;
        _catalog = catalog;
    }

    /// <summary>Gets whether the tile carries an unbroken bridge deck.</summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <returns><c>true</c> on a bridge.</returns>
    public bool IsBridgeAt(int worldTileX, int worldTileY) =>
        (_pieces.TryGet(worldTileX, worldTileY, out StructureTile structure) &&
            !structure.IsDestroyed &&
            this.IsBridge(structure.Type)) ||
        (Volatile.Read(ref _beneathCount) != 0 && _beneath.ContainsKey((worldTileX, worldTileY)));

    /// <summary>Gets whether a piece of this kind is a bridge.</summary>
    /// <param name="kind">The piece.</param>
    /// <returns><c>true</c> for a bridge.</returns>
    public bool IsBridge(StructureKind kind) => _catalog.TryGet(kind, out StructureDefinition definition) && definition.IsBridge;

    // Takes note of the floor beneath the piece on a tile (StructureKind.None when there is none).
    internal void NoteBeneath(int worldTileX, int worldTileY, StructureKind floor)
    {
        if (this.IsBridge(floor))
        {
            if (_beneath.TryAdd((worldTileX, worldTileY), 1))
            {
                _ = Interlocked.Increment(ref _beneathCount);
            }
        }
        else if (_beneath.TryRemove((worldTileX, worldTileY), out _))
        {
            _ = Interlocked.Decrement(ref _beneathCount);
        }
    }
}
