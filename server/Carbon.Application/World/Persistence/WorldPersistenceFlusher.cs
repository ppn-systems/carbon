// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Farming;
using Carbon.Application.World.Players;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Persistence;

/// <summary>
/// Owns the world's dirty persistence rows (chunk deltas and characters): collects them under the
/// world lock, saves them outside it, and puts the rows of a failed store back for the next flush. Never takes a lock;
/// the world calls the <c>*Locked</c> members inside its <c>_gate</c>.
/// </summary>
internal sealed class WorldPersistenceFlusher
{
    private readonly HashSet<long> _dirtyChunks = new();
    private readonly HashSet<long> _savingChunks = new();
    private readonly BuildRights? _buildRights;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly IChunkDeltaStore _chunkDeltaStore;
    private readonly ICharacterStore _characterStore;
    private readonly CharacterWriteLedger _writes;
    private readonly IBuildPermissionStore? _buildPermissionStore;
    private readonly string _worldId;
    private readonly FarmPlotBook? _farm;
    private readonly WorldRowsSaver _rows;

    public WorldPersistenceFlusher(
        ChunkWorld2D chunkWorld,
        IChunkDeltaStore chunkDeltaStore,
        ICharacterStore characterStore,
        IBuildPermissionStore? buildPermissionStore,
        string worldId,
        WorldRowsSaver rows,
        FarmPlotBook? farm = null,
        BuildRights? buildRights = null,
        CharacterWriteLedger? writes = null)
    {
        _writes = writes ?? new CharacterWriteLedger();
        _buildRights = buildRights;
        _farm = farm;
        _rows = rows ?? throw new ArgumentNullException(nameof(rows));
        _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
        _chunkDeltaStore = chunkDeltaStore ?? throw new ArgumentNullException(nameof(chunkDeltaStore));
        _characterStore = characterStore ?? throw new ArgumentNullException(nameof(characterStore));
        _buildPermissionStore = buildPermissionStore;
        _worldId = worldId ?? throw new ArgumentNullException(nameof(worldId));
    }

    /// <summary>Gets the packed keys of chunks changed since the last flush (shared with the services that edit chunks).</summary>
    public HashSet<long> DirtyChunks => _dirtyChunks;

    /// <summary>Counts the changed chunks the store does not hold yet, those being saved included. Call under the world lock.</summary>
    public int CountUnsavedChunksLocked()
    {
        int count = _dirtyChunks.Count;
        foreach (long key in _savingChunks)
        {
            count += _dirtyChunks.Contains(key) ? 0 : 1;
        }

        return count;
    }

    /// <summary>Marks the chunk holding a tile for the next flush.</summary>
    public void MarkTileDirty(int tileX, int tileY) =>
        _ = _dirtyChunks.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY)));

    /// <summary>Moves every dirty row (with the characters <paramref name="characters"/> snapshots) into a new batch. Call under the world lock.</summary>
    public FlushBatch CollectLocked(
        CharacterSaveQueue characters,
        Dictionary<ulong, PlayerState>.ValueCollection players,
        ulong currentTick)
    {
        ArgumentNullException.ThrowIfNull(characters);
        FlushBatch batch = new();
        if (_farm is { HasChanges: true })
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
                    _ = _savingChunks.Add(key);
                    batch.Chunks.Add(new ChunkDeltaRecord(
                        cx,
                        cy,
                        delta.Revision,
                        delta.GeneratorVersion,
                        delta.Serialize(currentTick),
                        _worldId));
                }
            }

            _dirtyChunks.Clear();
        }

        characters.CollectBatch(players, batch.Characters);
        this.TakeBoardsLocked(batch, 0);
        return batch;
    }

    /// <summary>
    /// Takes the paid boards of the batch's characters from <paramref name="first"/> on. Call under the world lock that took
    /// their records.
    /// </summary>
    public void TakeBoardsLocked(FlushBatch batch, int first)
    {
        ArgumentNullException.ThrowIfNull(batch);
        _rows.TakeBoardsLocked(batch.Characters, first, batch.Boards);
    }

    /// <summary>
    /// Saves a single transferred character record directly to <see cref="ICharacterStore"/> without flushing
    /// unrelated dirty chunks or other players (ADR-050).
    /// </summary>
    public Task SaveSingleCharacterAsync(CharacterRecord character, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(character);
        return _writes.WriteAsync(
            [character], current => current.Count > 0 ? _characterStore.SaveBatchAsync(current, ct) : Task.CompletedTask, ct);
    }

    /// <summary>
    /// Saves a collected batch outside the world lock. Each store is saved independently; a failure is recorded on the
    /// batch (with the rows to put back) and never stops the other stores.
    /// </summary>
    public async Task SaveAsync(FlushBatch batch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(batch);
        // A bag and the chest, furnace or plot it exchanged items with are one transaction, and so are a wallet and the
        // bounty board that paid into it.
        bool together = batch.Farm is not null || batch.Boards.Count > 0 || (batch.Chunks.Count > 0 && batch.Characters.Count > 0);
        if (together)
        {
            await this.SaveTogetherAsync(batch, ct).ConfigureAwait(false);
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
                await _writes.WriteAsync(
                    batch.Characters, current => current.Count > 0 ? _characterStore.SaveBatchAsync(current, ct) : Task.CompletedTask, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                batch.HasCharacterFailure = true;
                batch.Failures.Add(ex);
            }
        }

        // Each row is written or marked failed by now; whatever ends the save from here, what was written stays written.
        batch.RowsTried = true;
        if (_buildPermissionStore is not null && _buildRights is not null)
        {
            await _buildRights.SaveAsync(_buildPermissionStore, batch.Failures, ct).ConfigureAwait(false);
        }
    }

    // ADR-103 D9, ADR-175 D7: the plots, the chunks holding them, the bags that paid or gained and the boards that paid are
    // one transaction.
    private async Task SaveTogetherAsync(FlushBatch batch, CancellationToken ct)
    {
        try
        {
            await _rows.SaveAsync(batch.Farm, batch.Chunks, batch.Characters, batch.Boards, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            batch.HasChunkFailure = true;
            batch.HasCharacterFailure = true;
            batch.HasFarmFailure = batch.Farm is not null;
            batch.Failures.Add(ex);
        }
    }

    /// <summary>
    /// Puts back, for the next flush, the characters in <paramref name="unstored"/>: what they earned was not stored, and a
    /// saved bag never runs ahead of it (ADR-088). <paramref name="holdAll"/> puts the whole batch back, so what was
    /// exchanged stays saved together (ADR-059 D4). Call under the world lock, before <see cref="SaveAsync"/>.
    /// </summary>
    public static List<CharacterRecord> DeferUnstored(
        CharacterSaveQueue characters, CharacterExchanges exchanges, FlushBatch batch, IReadOnlySet<Guid> unstored, List<Guid> traded,
        bool holdAll)
    {
        List<CharacterRecord> deferred = holdAll
            ? [.. batch.Characters]
            : batch.Characters.FindAll(c => unstored.Contains(c.Id));
        _ = batch.Characters.RemoveAll(deferred.Contains);
        characters.Requeue(deferred);
        if (holdAll)
        {
            foreach (Guid id in traded)
            {
                exchanges.MarkTraded(id);
            }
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

    /// <summary>
    /// Releases the saved characters and puts back the rows of every failed store, or all of them if the save ended before
    /// their stores had answered. Call under the world lock, once for every collected batch.
    /// </summary>
    public void CompleteLocked(CharacterSaveQueue characters, FlushBatch batch)
    {
        ArgumentNullException.ThrowIfNull(characters);
        ArgumentNullException.ThrowIfNull(batch);

        // One save of a world runs at a time, so what was being saved is this batch.
        _savingChunks.Clear();
        if (batch.ChunksUnsaved)
        {
            for (int i = 0; i < batch.Chunks.Count; i++)
            {
                _ = _dirtyChunks.Add(Chunk2D.PackKey(batch.Chunks[i].ChunkX, batch.Chunks[i].ChunkY));
            }
        }

        if (batch.Characters.Count > 0)
        {
            if (batch.CharactersUnsaved)
            {
                characters.Requeue(batch.Characters);
            }
            else
            {
                characters.Release(batch.Characters);
            }
        }

        if (batch.FarmUnsaved)
        {
            _farm!.Requeue(batch.Farm);
        }
    }

    /// <summary>The rows of one flush and what failed while saving them.</summary>
    internal sealed class FlushBatch
    {
        public List<ChunkDeltaRecord> Chunks { get; } = [];

        public List<CharacterRecord> Characters { get; } = [];

        public List<Exception> Failures { get; } = [];

        /// <summary>Gets or sets whether the stores of the chunks, characters and plots have all answered.</summary>
        public bool RowsTried { get; set; }

        public bool HasChunkFailure { get; set; }

        public bool HasCharacterFailure { get; set; }

        /// <summary>Gets the owed records whose characters this batch writes as they were owed or newer.</summary>
        public List<CharacterRecord> CoveredOwed { get; } = [];

        public FarmPlotBatch? Farm { get; set; }

        /// <summary>Gets the boards that paid characters of this batch.</summary>
        public List<PaidBoard> Boards { get; } = [];

        public bool HasFarmFailure { get; set; }

        /// <summary>Gets whether the chunk rows are still unsaved: their store failed, or never answered.</summary>
        public bool ChunksUnsaved => this.HasChunkFailure || !this.RowsTried;

        /// <summary>Gets whether the character rows are still unsaved: their store failed, or never answered.</summary>
        public bool CharactersUnsaved => this.HasCharacterFailure || !this.RowsTried;

        /// <summary>Gets whether the batch has plot rows and they are still unsaved.</summary>
        [MemberNotNullWhen(true, nameof(Farm))]
        public bool FarmUnsaved => this.Farm is not null && (this.HasFarmFailure || !this.RowsTried);
    }
}
