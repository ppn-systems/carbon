// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Storage;

/// <summary>
/// The only writer of a <see cref="ChestState"/>, and the list of the chest tiles that hold something. Every write marks the
/// chunk for saving. Contents live in the chunk delta of each chest tile and persist across restarts (ADR-072). Call under
/// the world lock.
/// </summary>
internal sealed class ChestContents(
    ChunkWorld2D chunkWorld,
    ChestHalvesReader halves,
    ChestWindows windows,
    Action<int, int> markChunkDirty)
{
    private readonly ChunkWorld2D _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
    private readonly ChestHalvesReader _halves = halves ?? throw new ArgumentNullException(nameof(halves));
    private readonly ChestWindows _windows = windows ?? throw new ArgumentNullException(nameof(windows));
    private readonly Action<int, int> _markChunkDirty = markChunkDirty ?? throw new ArgumentNullException(nameof(markChunkDirty));
    private readonly HashSet<long> _stocked = new(64);

    /// <summary>Gets how many chest tiles hold something.</summary>
    public int StockedCount => _stocked.Count;

    /// <summary>Enumerates the chest tiles that hold something, as <see cref="TileKey"/> packs them.</summary>
    public HashSet<long>.Enumerator Stocked() => _stocked.GetEnumerator();

    /// <summary>
    /// Writes the halves given and tells whoever has either half open. <see langword="null"/> leaves a half as it is.
    /// </summary>
    public void Store(in ChestHalves chest, ChestState? primary, ChestState? secondary)
    {
        ChestPair pair = chest.Pair;
        if (primary is not null)
        {
            this.Write(chest.PrimaryDelta, pair.PrimaryX, pair.PrimaryY, primary);
        }

        if (secondary is not null && chest.SecondaryDelta is { } delta)
        {
            this.Write(delta, pair.SecondaryX, pair.SecondaryY, secondary);
        }

        _windows.Tell(in pair, primary ?? chest.Primary, secondary ?? chest.Secondary);
    }

    /// <summary>Gets whether the tile can be filled: its chunk is there and it holds nothing.</summary>
    public bool CanFill(int tileX, int tileY) =>
        _halves.TryGetDelta(tileX, tileY, out _) && (!_halves.TryGetContents(tileX, tileY, out ChestState? held) || held!.IsEmpty);

    /// <summary>Gives the tile its first contents; nobody is told. Leaves a tile that cannot be filled as it is.</summary>
    public void Fill(int tileX, int tileY, ChestState chest)
    {
        ArgumentNullException.ThrowIfNull(chest);
        if (this.CanFill(tileX, tileY) && _halves.TryGetDelta(tileX, tileY, out ChunkDelta? delta))
        {
            this.Write(delta!, tileX, tileY, chest);
        }
    }

    /// <summary>
    /// Fills an empty chest at (<paramref name="tileX"/>, <paramref name="tileY"/>) with <paramref name="items"/> and tells
    /// whoever has it open. Leaves a stocked chest as it is.
    /// </summary>
    public void SeedLootIfEmptyLocked(
        int tileX, int tileY, ReadOnlySpan<StoredItemSlot> items, long filledAtUnixMs = 0L, ulong[]? openers = null)
    {
        if (items.IsEmpty || !this.CanFill(tileX, tileY))
        {
            return;
        }

        ChestState chest = new() { FilledAtUnixMs = filledAtUnixMs, Openers = openers ?? [] };
        int count = Math.Min(items.Length, ChestState.SlotCount);
        for (int i = 0; i < count; i++)
        {
            if (!items[i].IsEmpty)
            {
                chest.SetSlot(i, in items[i]);
            }
        }

        if (chest.IsEmpty)
        {
            return;
        }

        this.Fill(tileX, tileY, chest);
        _windows.Refresh(tileX, tileY);
    }

    /// <summary>Writes the time on the chest of the tile and keeps what it holds.</summary>
    public void StampLocked(int tileX, int tileY, long filledAtUnixMs)
    {
        if (!_halves.TryGetDelta(tileX, tileY, out ChunkDelta? delta))
        {
            return;
        }

        ChestState chest = _halves.TryGetContents(tileX, tileY, out ChestState? held) ? held! : new ChestState();
        chest.FilledAtUnixMs = filledAtUnixMs;
        this.Write(delta!, tileX, tileY, chest);
    }

    /// <summary>Gets whether the chest on the tile holds nothing and was last filled at or before <paramref name="filledAtUnixMs"/>.</summary>
    public bool IsEmptySinceLocked(int tileX, int tileY, long filledAtUnixMs)
    {
        if (!_halves.TryGetDelta(tileX, tileY, out _))
        {
            return false;
        }

        return !_halves.TryGetContents(tileX, tileY, out ChestState? chest) ||
            (chest!.IsEmpty && chest.FilledAtUnixMs <= filledAtUnixMs);
    }

    /// <summary>Forgets the tile and takes what it stores out of its chunk.</summary>
    /// <returns><see langword="false"/> when it stored nothing.</returns>
    public bool TryRemove(int tileX, int tileY, out ChestState? chest)
    {
        _ = _stocked.Remove(TileKey.Pack(tileX, tileY));
        if (!_halves.TryGetContents(tileX, tileY, out chest) || !_halves.TryGetDelta(tileX, tileY, out ChunkDelta? delta))
        {
            return false;
        }

        delta!.Contents.SetChest(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), null);
        _markChunkDirty(tileX, tileY);
        return true;
    }

    /// <summary>Rebuilds the stocked chest list from loaded chunk deltas (after boot).</summary>
    public void RebuildLocked()
    {
        _stocked.Clear();
        ReadOnlySpan<ChunkDelta> deltas = _chunkWorld.Deltas;
        for (int d = 0; d < deltas.Length; d++)
        {
            ChunkDelta delta = deltas[d];
            foreach (KeyValuePair<int, ChestState> kvp in delta.Contents.Chests)
            {
                if (!kvp.Value.IsEmpty)
                {
                    int tileX = (delta.ChunkX * Chunk2D.Size) + (kvp.Key % Chunk2D.Size);
                    int tileY = (delta.ChunkY * Chunk2D.Size) + (kvp.Key / Chunk2D.Size);
                    _ = _stocked.Add(TileKey.Pack(tileX, tileY));
                }
            }
        }
    }

    private void Write(ChunkDelta delta, int tileX, int tileY, ChestState chest)
    {
        delta.Contents.SetChest(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), chest);
        long key = TileKey.Pack(tileX, tileY);
        _ = chest.IsEmpty ? _stocked.Remove(key) : _stocked.Add(key);
        _markChunkDirty(tileX, tileY);
    }
}
