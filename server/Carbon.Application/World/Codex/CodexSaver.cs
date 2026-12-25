// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Players;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Codex;

/// <summary>
/// Writes codices to <see cref="ICodexStore"/> and keeps what is not yet written (ADR-079). A codex never read is never
/// written over the stored one: what its visit found is added to it.
/// </summary>
internal sealed class CodexSaver(
    Lock gate,
    PlayerRegistry players,
    ICodexStore? store,
    CodexTransferCache cache,
    CodexLoader loader,
    ILogger? logger,
    TimeProvider time)
{
    // Characters whose snapshot in the cache this world still has to write, under gate.
    private readonly HashSet<Guid> _toWrite = [];

    /// <summary>Counts a world the character is in, so their cached codex stays.</summary>
    public void OnPlayerEnteredLocked(Guid characterId) => cache.Enter(characterId);

    /// <summary>Snapshots a leaving/transferring player's codex into the transfer cache and stages persistence if dirty.</summary>
    public void OnPlayerRemovedLocked(PlayerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        CharacterCodexRecord snap = CodexBinaryCodec.Serialize(state.SourceCharacter.Id, state.Codex, time.GetUtcNow());

        // A codex never read holds this visit alone: it is added to the stored one, never written or handed over as it.
        if (!state.Codex.IsHydrated)
        {
            if (store is not null)
            {
                cache.Unsaved.Add(snap);
            }

        }
        else if (state.Codex.IsDirty)
        {
            cache.Store(snap);
            if (store is not null)
            {
                _ = _toWrite.Add(snap.CharacterId);
            }
        }

        state.Codex.IsDirty = false;
        cache.Leave(snap.CharacterId);
    }

    /// <summary>Flushes all dirty online and pending-leave players' codex records to <see cref="ICodexStore"/>.</summary>
    public Task FlushDirtyAsync(CancellationToken ct = default) => cache.Flushes.RunAsync(this.FlushAllAsync, ct);

    // A whole row is written each time, so two flushes side by side could leave the older one: one at a time, over all worlds.
    private async Task FlushAllAsync(CancellationToken ct)
    {
        await loader.RetryLoadsAsync(ct).ConfigureAwait(false);
        await this.WriteUnsavedAsync(ct).ConfigureAwait(false);

        List<Guid> ids;
        DateTimeOffset now = time.GetUtcNow();

        lock (gate)
        {
            foreach (KeyValuePair<ulong, PlayerState> kvp in players)
            {
                this.SnapshotLocked(kvp.Value, now);
            }

            if (store is null)
            {
                return;
            }

            ids = [.. _toWrite];
            _toWrite.Clear();
        }

        foreach (Guid id in ids)
        {
            try
            {
                await this.WriteNewestAsync(id, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                lock (gate)
                {
                    _ = _toWrite.Add(id);
                }

                logger?.LogWarning(ex, "Failed to persist codex for character {CharacterId}", id);
            }
        }
    }

    private void SnapshotLocked(PlayerState player, DateTimeOffset now)
    {
        if (!player.Codex.IsDirty || !player.Codex.IsHydrated)
        {
            return;
        }

        cache.Store(CodexBinaryCodec.Serialize(player.SourceCharacter.Id, player.Codex, now));
        if (store is not null)
        {
            _ = _toWrite.Add(player.SourceCharacter.Id);
        }

        player.Codex.IsDirty = false;
    }

    // Writes what the cache holds now, which may be newer than what this world snapshotted: another world's, never older.
    private async Task WriteNewestAsync(Guid characterId, CancellationToken ct)
    {
        if (cache.TryGetUnwritten(characterId, out CharacterCodexRecord? record, out ulong number))
        {
            await store!.UpsertAsync(record!, ct).ConfigureAwait(false);
            cache.MarkWritten(characterId, number);
        }
    }

    // Visits that ended before their codex was read: read it now and add them. A character online here takes them when
    // its own load succeeds.
    private async Task WriteUnsavedAsync(CancellationToken ct)
    {
        if (store is null)
        {
            return;
        }

        List<CharacterCodexRecord> visits;
        lock (gate)
        {
            HashSet<Guid> online = [];
            foreach (KeyValuePair<ulong, PlayerState> kvp in players)
            {
                _ = online.Add(kvp.Value.SourceCharacter.Id);
            }

            visits = cache.Unsaved.BeginWrites(id => !online.Contains(id));
        }

        foreach (CharacterCodexRecord visit in visits)
        {
            bool written = false;
            try
            {
                CharacterCodexRecord? stored = await store.LoadAsync(visit.CharacterId, ct).ConfigureAwait(false);
                CharacterCodexRecord whole = stored is null ? visit : CodexUnsaved.Sum(stored, visit);
                await store.UpsertAsync(whole, ct).ConfigureAwait(false);
                cache.StoreSaved(whole);
                written = true;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                logger?.LogWarning(ex, "Failed to persist codex for character {CharacterId}", visit.CharacterId);
            }
            finally
            {
                cache.Unsaved.EndWrite(visit, written);
            }

            if (!written)
            {
                // The other visits stay waiting for the next flush.
                foreach (CharacterCodexRecord waiting in visits.GetRange(visits.IndexOf(visit) + 1, visits.Count - visits.IndexOf(visit) - 1))
                {
                    cache.Unsaved.EndWrite(waiting, written: false);
                }

                return;
            }
        }
    }

    /// <summary>Flushes a single transferred character's dirty codex record outside the world lock (ADR-050, ADR-079).</summary>
    public Task FlushCharacterDirtyAsync(Guid characterId, CancellationToken ct = default) =>
        cache.Flushes.RunAsync(token => this.FlushOneAsync(characterId, token), ct);

    private async Task FlushOneAsync(Guid characterId, CancellationToken ct)
    {
        lock (gate)
        {
            DateTimeOffset now = time.GetUtcNow();
            foreach (KeyValuePair<ulong, PlayerState> kvp in players)
            {
                if (kvp.Value.SourceCharacter.Id == characterId)
                {
                    this.SnapshotLocked(kvp.Value, now);
                }
            }

            _ = _toWrite.Remove(characterId);
        }

        if (store is null)
        {
            return;
        }

        try
        {
            await this.WriteNewestAsync(characterId, ct).ConfigureAwait(false);
        }
        catch
        {
            lock (gate)
            {
                _ = _toWrite.Add(characterId);
            }

            throw;
        }
    }
}
