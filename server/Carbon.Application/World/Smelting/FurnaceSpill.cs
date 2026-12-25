// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Persistence;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Loot;
using Carbon.Items.Containers;
using Carbon.Items.Smelting;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Smelting;

/// <summary>
/// The furnaces that hold something, and what becomes of the contents of one that is gone: they are spilled on the ground
/// where it stood (ADR-053 D5). The order in which furnaces were stocked is the order they are spilled in, and so of the new
/// entity ids. Call under the world lock.
/// </summary>
internal sealed class FurnaceSpill(
    FurnaceTiles tiles, ChunkWorld2D chunkWorld, GroundLootService groundLoot, float tileSize, WorldPersistenceFlusher flusher)
{
    private readonly FurnaceTiles _tiles = tiles ?? throw new ArgumentNullException(nameof(tiles));
    private readonly ChunkWorld2D _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
    private readonly GroundLootService _groundLoot = groundLoot ?? throw new ArgumentNullException(nameof(groundLoot));
    private readonly WorldPersistenceFlusher _flusher = flusher ?? throw new ArgumentNullException(nameof(flusher));
    private readonly HashSet<long> _stocked = new(64);
    private readonly List<long> _gone = new(16);

    /// <summary>Forgets every furnace.</summary>
    public void Clear() => _stocked.Clear();

    /// <summary>Remembers that the furnace of the key holds something.</summary>
    public void Stock(long key) => _ = _stocked.Add(key);

    /// <summary>Forgets a furnace that holds nothing.</summary>
    public void Empty(long key) => _ = _stocked.Remove(key);

    /// <summary>Spills the contents of the furnaces that no longer stand.</summary>
    public void SweepLocked()
    {
        _gone.Clear();
        foreach (long key in _stocked)
        {
            (int tileX, int tileY) = FurnaceTiles.Tile(key);
            if (!_tiles.Stands(tileX, tileY))
            {
                _gone.Add(key);
            }
        }

        for (int i = 0; i < _gone.Count; i++)
        {
            this.Spill(_gone[i]);
        }
    }

    /// <summary>
    /// Spills a furnace the moment it is torn down, so that a new one on its tile starts empty. Told of every removed
    /// structure tile; the sweep still catches one that went without a word.
    /// </summary>
    public void OnStructureRemovedLocked(int tileX, int tileY)
    {
        long key = FurnaceTiles.Key(tileX, tileY);
        if (_stocked.Contains(key) && !_tiles.Stands(tileX, tileY))
        {
            this.Spill(key);
        }
    }

    private void Spill(long key)
    {
        _ = _stocked.Remove(key);
        (int tileX, int tileY) = FurnaceTiles.Tile(key);
        if (!_chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) || delta is null)
        {
            return;
        }

        int localX = Chunk2D.ToLocalCoord(tileX);
        int localY = Chunk2D.ToLocalCoord(tileY);
        if (!delta.Contents.TryGetFurnace(localX, localY, out FurnaceState furnace))
        {
            return;
        }

        Vector2 at = new((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);
        FurnaceContents contents = FurnaceSlots.EmptyOut(ref furnace);
        this.Drop(at, contents.Input);
        this.Drop(at + new Vector2(6f, 0f), contents.Fuel);
        this.Drop(at + new Vector2(-6f, 4f), contents.Output);
        delta.Contents.SetFurnace(localX, localY, in furnace);
        _flusher.MarkTileDirty(tileX, tileY);
    }

    private void Drop(Vector2 at, in ItemSlot stack)
    {
        if (!stack.IsEmpty)
        {
            _groundLoot.Spawn(at, in stack);
        }
    }
}
