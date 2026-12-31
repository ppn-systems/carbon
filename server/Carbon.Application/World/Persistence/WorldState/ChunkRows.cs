// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.World;
using Carbon.Application.World.Core.Persistence;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Persistence.WorldState;

/// <summary>
/// The chunk rows of a world from dirty to stored: which wait, which are being saved, and which come back. The
/// <c>*Locked</c> members are called under the world lock; one save of a world runs at a time.
/// </summary>
internal sealed class ChunkRows(
    ChunkWorld2D chunkWorld,
    Carbon.Application.Data.Stores.World.ChunkDeltaStore store,
    DirtyChunks unsaved,
    string worldId)
{
    private readonly HashSet<long> _savingChunks = new();
    private readonly HashSet<long> _dirtyChunks = (unsaved ?? throw new ArgumentNullException(nameof(unsaved))).Keys;

    /// <summary>Counts the changed chunks the store does not hold yet, those being saved included.</summary>
    public int CountUnsavedLocked()
    {
        int count = _dirtyChunks.Count;
        foreach (long key in _savingChunks)
        {
            count += _dirtyChunks.Contains(key) ? 0 : 1;
        }

        return count;
    }

    /// <summary>Moves every dirty chunk into <paramref name="chunks"/>.</summary>
    public void CollectLocked(List<ChunkDeltaRecord> chunks, ulong currentTick)
    {
        if (_dirtyChunks.Count == 0)
        {
            return;
        }

        foreach (long key in _dirtyChunks)
        {
            int cx = (int)(key >> 32);
            int cy = (int)(uint)key;
            if (chunkWorld.TryGetDelta(cx, cy, out ChunkDelta? delta) && delta is not null)
            {
                _ = _savingChunks.Add(key);
                chunks.Add(new ChunkDeltaRecord(
                    cx,
                    cy,
                    delta.Revision,
                    delta.GeneratorVersion,
                    delta.Serialize(currentTick),
                    worldId));
            }
        }

        _dirtyChunks.Clear();
    }

    /// <summary>Saves collected rows, outside the world lock.</summary>
    public Task SaveAsync(List<ChunkDeltaRecord> chunks, CancellationToken ct) => store.SaveBatchAsync(chunks, ct);

    /// <summary>Keeps the chunk rows out of the batch, for the next flush.</summary>
    public void HoldBackLocked(WorldPersistenceFlusher.FlushBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        this.Requeue(batch.Chunks);
        batch.Chunks.Clear();
    }

    /// <summary>Ends the save of a batch's chunks: they come back when they were not stored.</summary>
    public void CompleteLocked(WorldPersistenceFlusher.FlushBatch batch)
    {
        // One save of a world runs at a time, so what was being saved is this batch.
        _savingChunks.Clear();
        if (batch.ChunksUnsaved)
        {
            this.Requeue(batch.Chunks);
        }
    }

    private void Requeue(List<ChunkDeltaRecord> chunks)
    {
        for (int i = 0; i < chunks.Count; i++)
        {
            _ = _dirtyChunks.Add(Chunk2D.PackKey(chunks[i].ChunkX, chunks[i].ChunkY));
        }
    }
}
