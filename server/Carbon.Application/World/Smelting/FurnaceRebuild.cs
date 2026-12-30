// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Persistence;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Crafting;
using Carbon.Items.Smelting;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Smelting;

/// <summary>
/// Takes furnaces up again from what a chunk holds: all of them after boot (ADR-053 D4), one of them when it is built again
/// after a base defence battle (ADR-096 D4). Call under the world lock.
/// </summary>
internal sealed class FurnaceRebuild(
    ChunkWorld2D chunkWorld, BurningFurnaces burning, FurnaceSpill spill, WorldTables tables, DirtyChunks unsaved)
{
    private readonly ChunkWorld2D _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
    private readonly BurningFurnaces _burning = burning ?? throw new ArgumentNullException(nameof(burning));
    private readonly FurnaceSpill _spill = spill ?? throw new ArgumentNullException(nameof(spill));
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly DirtyChunks _unsaved = unsaved ?? throw new ArgumentNullException(nameof(unsaved));
    private readonly List<long> _stale = new(8);

    /// <summary>Rebuilds the burning and stocked furnaces from the loaded chunk deltas.</summary>
    public void RebuildLocked()
    {
        _burning.Clear();
        _spill.Clear();
        SmeltingTable table = _tables.ItemRules.RecipeCatalog.Smelting;
        ReadOnlySpan<ChunkDelta> deltas = _chunkWorld.Deltas;
        for (int d = 0; d < deltas.Length; d++)
        {
            ChunkDelta delta = deltas[d];
            foreach (KeyValuePair<int, FurnaceState> kvp in delta.Contents.Furnaces)
            {
                long key = KeyIn(delta, kvp.Key);
                _spill.Stock(key);
                if (FurnaceSmelter.CanProgress(kvp.Value, table))
                {
                    _burning.Activate(key, kvp.Value);
                }
            }
        }

        // A furnace saved lit that can no longer smelt goes out (the tick only puts out burning furnaces).
        for (int d = 0; d < deltas.Length; d++)
        {
            ChunkDelta delta = deltas[d];
            foreach (KeyValuePair<int, StructureTile> kvp in delta.Buildings.Structures)
            {
                long key = KeyIn(delta, kvp.Key);
                if (kvp.Value.Type == StructureKind.Furnace && kvp.Value.DoorState == DoorState.Open && !_burning.Burns(key))
                {
                    _stale.Add(key);
                }
            }
        }

        for (int i = 0; i < _stale.Count; i++)
        {
            (int tileX, int tileY) = TileKey.Unpack(_stale[i]);
            _burning.SetLit(tileX, tileY, lit: false);
        }

        _stale.Clear();
    }

    /// <summary>Puts back the contents of a furnace built again after a base defence battle.</summary>
    /// <param name="tileX">World tile X.</param>
    /// <param name="tileY">World tile Y.</param>
    /// <param name="state">What it held when it broke.</param>
    public void RestoreLocked(int tileX, int tileY, in FurnaceState state)
    {
        if (state.IsEmpty || !_chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) || delta is null)
        {
            return;
        }

        delta.Contents.SetFurnace(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), in state);
        long key = TileKey.Pack(tileX, tileY);
        _spill.Stock(key);
        if (FurnaceSmelter.CanProgress(state, _tables.ItemRules.RecipeCatalog.Smelting))
        {
            _burning.Activate(key, in state);
        }

        _unsaved.MarkTileDirty(tileX, tileY);
    }

    private static long KeyIn(ChunkDelta delta, int localIndex) =>
        TileKey.Pack((delta.ChunkX * Chunk2D.Size) + (localIndex % Chunk2D.Size), (delta.ChunkY * Chunk2D.Size) + (localIndex / Chunk2D.Size));
}
