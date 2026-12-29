// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using Carbon.Maps.Data;

namespace Carbon.Maps.Streaming;

/// <summary>
/// The loaded chunks by coordinate. Read from any thread without a lock, written under the chunk lock. Every tile that
/// movement, sight and pathfinding ask for looks a chunk up here, so a table of recent chunks answers first.
/// </summary>
internal sealed class ResidentChunks
{
    // A square of 64 by 64 chunks has a slot for each of its chunks. Chunks farther apart may share one: the latest has it.
    private const int SlotBits = 6;
    private const int SlotMask = (1 << SlotBits) - 1;

    private readonly ConcurrentDictionary<long, Chunk2D> _all = new(ChunkKeyComparer.Instance);
    private readonly Chunk2D?[] _slots = new Chunk2D?[1 << (2 * SlotBits)];

    /// <summary>Gets the number of loaded chunks.</summary>
    public int Count => _all.Count;

    /// <summary>Gets a loaded chunk.</summary>
    public bool TryGet(int chunkX, int chunkY, [NotNullWhen(true)] out Chunk2D? chunk)
    {
        chunk = Volatile.Read(ref this.SlotOf(chunkX, chunkY));
        return (chunk is not null && chunk.ChunkX == chunkX && chunk.ChunkY == chunkY) ||
            _all.TryGetValue(Chunk2D.PackKey(chunkX, chunkY), out chunk);
    }

    /// <summary>Publishes a fully built chunk, in place of the one at its coordinates if there is one. Call under the lock.</summary>
    public void Put(Chunk2D chunk)
    {
        _all[chunk.Key] = chunk;
        Volatile.Write(ref this.SlotOf(chunk.ChunkX, chunk.ChunkY), chunk);
    }

    /// <summary>Takes a chunk out. Call under the lock, before the chunk is reused.</summary>
    /// <returns>Whether it was loaded.</returns>
    public bool Remove(Chunk2D chunk)
    {
        ref Chunk2D? slot = ref this.SlotOf(chunk.ChunkX, chunk.ChunkY);
        if (ReferenceEquals(slot, chunk))
        {
            Volatile.Write(ref slot, null);
        }

        return _all.TryRemove(chunk.Key, out _);
    }

    private ref Chunk2D? SlotOf(int chunkX, int chunkY) =>
        ref _slots[((chunkY & SlotMask) << SlotBits) | (chunkX & SlotMask)];
}
