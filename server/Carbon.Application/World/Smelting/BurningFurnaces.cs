// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Core.Persistence;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Scene;
using Carbon.Application.World.Replication.Visibility;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Smelting;

/// <summary>
/// The furnaces the tick advances, those that can make progress, and their lit state, which travels as the structure's
/// door state (ADR-053 D3, D6). The order is kept by the tick's walk backwards with swap-removal. Call under the world lock.
/// </summary>
internal sealed class BurningFurnaces(
    ChunkWorld2D chunkWorld, AreaOfInterest area, OutboundTickBuffer outbound, DirtyChunks unsaved)
{
    private readonly ChunkWorld2D _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
    private readonly AreaOfInterest _area = area ?? throw new ArgumentNullException(nameof(area));
    private readonly OutboundTickBuffer _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
    private readonly DirtyChunks _unsaved = unsaved ?? throw new ArgumentNullException(nameof(unsaved));
    private readonly List<long> _order = new(64);
    private readonly HashSet<long> _set = new(64);

    /// <summary>Gets the number of furnaces the tick advances.</summary>
    public int Count => _order.Count;

    /// <summary>Gets the key of the furnace at <paramref name="index"/>.</summary>
    public long this[int index] => _order[index];

    /// <summary>Gets whether the furnace of the key is advanced by the tick.</summary>
    public bool Burns(long key) => _set.Contains(key);

    /// <summary>Forgets every furnace, without putting any out.</summary>
    public void Clear()
    {
        _order.Clear();
        _set.Clear();
    }

    /// <summary>
    /// Takes a furnace up. A smelt already under way is lit here: the tick lights a furnace only when it starts one, so a
    /// furnace taken up part-way through (world start, built again after a battle, output taken out) would stay dark.
    /// </summary>
    public void Activate(long key, in FurnaceState furnace)
    {
        if (!_set.Add(key))
        {
            return;
        }

        _order.Add(key);
        if (furnace.IsSmelting)
        {
            (int tileX, int tileY) = TileKey.Unpack(key);
            this.SetLit(tileX, tileY, lit: true);
        }
    }

    /// <summary>Drops the furnace at <paramref name="index"/>; the last one takes its place.</summary>
    public void RemoveAt(int index)
    {
        long key = _order[index];
        int last = _order.Count - 1;
        _order[index] = _order[last];
        _order.RemoveAt(last);
        _ = _set.Remove(key);
    }

    /// <summary>Lights or puts out the furnace on a tile and replicates the change.</summary>
    public void SetLit(int tileX, int tileY, bool lit)
    {
        if (_chunkWorld.Buildings.SetFurnaceLit(tileX, tileY, lit, out StructureTile _))
        {
            this.Replicate(tileX, tileY);
        }
    }

    // The lit state is saved with the chunk and sent to the players near the furnace.
    private void Replicate(int tileX, int tileY)
    {
        _unsaved.MarkTileDirty(tileX, tileY);
        (int offset, int count) = _area.AppendTileRecipients(tileX, tileY);
        if (count > 0)
        {
            _outbound.Pending.StructureChanges.Add(OutboundStructureChange.Of(_chunkWorld.Buildings, offset, count, tileX, tileY));
        }
    }
}
