// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Farming;
using Carbon.Application.World.Players;
using Carbon.Application.World.Treasure;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Persistence;

/// <summary>
/// Owns the world's dirty persistence rows (chunk deltas, characters, build permission writes): collects them under the
/// world lock, saves them outside it, and puts the rows of a failed store back for the next flush. Never takes a lock;
/// the world calls the <c>*Locked</c> members inside its <c>_gate</c>.
/// </summary>
internal sealed class WorldPersistenceFlusher
{
    private readonly HashSet<long> _dirtyChunks = new();
    private readonly List<(ulong OwnerId, ulong GuestId, bool Allow)> _pendingPermissionWrites = [];
    private readonly ChunkWorld2D _chunkWorld;
    private readonly IChunkDeltaStore _chunkDeltaStore;
    private readonly ICharacterStore _characterStore;
    private readonly IBuildPermissionStore? _buildPermissionStore;
    private readonly string _worldId;
    private readonly FarmPlotBook? _farm;
    private readonly IFarmPlotStore? _farmStore;

    public WorldPersistenceFlusher(
        ChunkWorld2D chunkWorld,
        IChunkDeltaStore chunkDeltaStore,
        ICharacterStore characterStore,
        IBuildPermissionStore? buildPermissionStore,
        string worldId,
        FarmPlotBook? farm = null,
        IFarmPlotStore? farmStore = null)
    {
        _farm = farm;
        _farmStore = farmStore;
        _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
        _chunkDeltaStore = chunkDeltaStore ?? throw new ArgumentNullException(nameof(chunkDeltaStore));
        _characterStore = characterStore ?? throw new ArgumentNullException(nameof(characterStore));
        _buildPermissionStore = buildPermissionStore;
        _worldId = worldId ?? throw new ArgumentNullException(nameof(worldId));
    }

    /// <summary>Gets the packed keys of chunks changed since the last flush (shared with the services that edit chunks).</summary>
    public HashSet<long> DirtyChunks => _dirtyChunks;

    /// <summary>Marks the chunk holding a tile for the next flush.</summary>
    public void MarkTileDirty(int tileX, int tileY) =>
        _ = _dirtyChunks.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY)));

    /// <summary>Queues a build permission grant or revoke for the next flush (ADR-046 D6).</summary>
    public void QueuePermissionWrite(ulong ownerId, ulong guestId, bool allow) =>
        _pendingPermissionWrites.Add((ownerId, guestId, allow));

    /// <summary>Moves every dirty row (with the characters <paramref name="characters"/> snapshots) into a new batch. Call under the world lock.</summary>
    public FlushBatch CollectLocked(
        CharacterPersistenceService characters,
        Dictionary<ulong, PlayerState>.ValueCollection players,
        ulong currentTick,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(characters);
        FlushBatch batch = new();
        if (_farmStore is not null && _farm is { HasChanges: true })
        {
            batch.Farm = _farm.Collect(_worldId);
        }

        if (_dirtyChunks.Count > 0)
        {
            foreach (long key in _dirtyChunks)
            {
                int cx = (int)(key >> 32);
                int cy = (int)(uint)key;
                if (_chunkWorld.TryGetDelta(cx, cy, out ChunkDelta? delta) && delta is not null)
                {
                    batch.Chunks.Add(new ChunkDeltaRecord(
                        cx,
                        cy,
                        delta.Revision,
                        delta.GeneratorVersion,
                        delta.Serialize(currentTick),
                        now,
                        _worldId));
                }
            }

            _dirtyChunks.Clear();
        }

        characters.CollectBatch(players, batch.Characters);
        if (_pendingPermissionWrites.Count > 0)
        {
            batch.Permissions.AddRange(_pendingPermissionWrites);
            _pendingPermissionWrites.Clear();
        }

        return batch;
    }

    /// <summary>
    /// Saves a single transferred character record directly to <see cref="ICharacterStore"/> without flushing
    /// unrelated dirty chunks or other players (ADR-050).
    /// </summary>
    public Task SaveSingleCharacterAsync(CharacterRecord character, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(character);
        return _characterStore.SaveBatchAsync([character], ct);
    }

    /// <summary>
    /// Saves a collected batch outside the world lock. Each store is saved independently; a failure is recorded on the
    /// batch (with the rows to put back) and never stops the other stores.
    /// </summary>
    public async Task SaveAsync(FlushBatch batch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(batch);
        // A bag and the chest, furnace or plot it exchanged items with are one transaction, plots or not.
        bool together = _farmStore is not null && (batch.Farm is not null || (batch.Chunks.Count > 0 && batch.Characters.Count > 0));
        if (together)
        {
            await this.SaveFarmAsync(batch, batch.Farm, ct).ConfigureAwait(false);
        }

        if (!together && batch.Chunks.Count > 0)
        {
            try
            {
                await _chunkDeltaStore.SaveBatchAsync(batch.Chunks, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                batch.HasChunkFailure = true;
                batch.Failures.Add(ex);
            }
        }

        if (!together && batch.Characters.Count > 0)
        {
            try
            {
                await _characterStore.SaveBatchAsync(batch.Characters, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                batch.HasCharacterFailure = true;
                batch.Failures.Add(ex);
            }
        }

        if (_buildPermissionStore is null)
        {
            return;
        }

        for (int i = 0; i < batch.Permissions.Count; i++)
        {
            (ulong ownerId, ulong guestId, bool allow) = batch.Permissions[i];
            try
            {
                if (allow)
                {
                    await _buildPermissionStore.GrantAsync(ownerId, guestId, ct).ConfigureAwait(false);
                }
                else
                {
                    await _buildPermissionStore.RevokeAsync(ownerId, guestId, ct).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                batch.FailedPermissions.Add((ownerId, guestId, allow));
                batch.Failures.Add(ex);
            }
        }
    }

    // ADR-103 D9: the plots, the chunks holding them and the bags that paid or gained are one transaction.
    private async Task SaveFarmAsync(FlushBatch batch, FarmPlotBatch? farm, CancellationToken ct)
    {
        try
        {
            await _farmStore!.CommitAsync(new FarmCommit(_worldId, farm?.Plots ?? [], farm?.Removed ?? [], batch.Chunks, batch.Characters), ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            batch.HasChunkFailure = true;
            batch.HasCharacterFailure = true;
            batch.HasFarmFailure = farm is not null;
            batch.Failures.Add(ex);
        }
    }

    /// <summary>
    /// Puts back, for the next flush, the characters whose treasure hunt was not saved (ADR-088: a saved bag never runs
    /// ahead of its hunt). One of them having traded puts the whole batch back, so partners stay saved together
    /// (ADR-059 D4). Call under the world lock, before <see cref="SaveAsync"/>.
    /// </summary>
    public static List<CharacterRecord> DeferUnsavedHunts(
        CharacterPersistenceService characters, FlushBatch batch, TreasureHuntLedger.Batch hunts, List<Guid> traded)
    {
        List<CharacterRecord> deferred = traded.Count > 0
            ? [.. batch.Characters]
            : batch.Characters.FindAll(c => hunts.HasHuntOf(c.Id));
        _ = batch.Characters.RemoveAll(deferred.Contains);
        characters.Requeue(deferred);
        foreach (Guid id in traded)
        {
            characters.MarkTraded(id);
        }

        return deferred;
    }

    /// <summary>Keeps out of the batch the plots of characters whose bag stays behind. Call under the world lock.</summary>
    public void HoldBackPlotsLocked(FlushBatch batch, IReadOnlySet<Guid> characters)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (batch.Farm is { } farm)
        {
            _farm!.HoldBack(farm, characters);
        }
    }

    /// <summary>Keeps the chunk rows out of the batch, for the next flush. Call under the world lock.</summary>
    public void HoldBackChunksLocked(FlushBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        foreach (ChunkDeltaRecord chunk in batch.Chunks)
        {
            _ = _dirtyChunks.Add(Chunk2D.PackKey(chunk.ChunkX, chunk.ChunkY));
        }

        batch.Chunks.Clear();
    }

    /// <summary>Releases the saved characters and puts the rows of every failed store back. Call under the world lock.</summary>
    public void CompleteLocked(CharacterPersistenceService characters, FlushBatch batch)
    {
        ArgumentNullException.ThrowIfNull(characters);
        ArgumentNullException.ThrowIfNull(batch);
        if (batch.HasChunkFailure)
        {
            for (int i = 0; i < batch.Chunks.Count; i++)
            {
                _ = _dirtyChunks.Add(Chunk2D.PackKey(batch.Chunks[i].ChunkX, batch.Chunks[i].ChunkY));
            }
        }

        if (batch.Characters.Count > 0)
        {
            if (batch.HasCharacterFailure)
            {
                characters.Requeue(batch.Characters);
            }
            else
            {
                characters.Release(batch.Characters);
            }
        }

        _pendingPermissionWrites.AddRange(batch.FailedPermissions);
        if (batch.HasFarmFailure)
        {
            _farm!.Requeue(batch.Farm!);
        }
    }

    /// <summary>The rows of one flush and what failed while saving them.</summary>
    internal sealed class FlushBatch
    {
        public List<ChunkDeltaRecord> Chunks { get; } = [];

        public List<CharacterRecord> Characters { get; } = [];

        public List<(ulong OwnerId, ulong GuestId, bool Allow)> Permissions { get; } = [];

        public List<(ulong OwnerId, ulong GuestId, bool Allow)> FailedPermissions { get; } = [];

        public List<Exception> Failures { get; } = [];

        public bool HasChunkFailure { get; set; }

        public bool HasCharacterFailure { get; set; }

        public FarmPlotBatch? Farm { get; set; }

        public bool HasFarmFailure { get; set; }
    }
}
