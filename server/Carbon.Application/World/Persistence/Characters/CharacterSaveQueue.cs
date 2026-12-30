// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Persistence.Characters;

/// <summary>
/// The character records on their way to the store: those waiting for the next save (dirty) and those handed to it whose
/// save has not committed yet (in flight). Call under the world lock.
/// </summary>
internal sealed class CharacterSaveQueue(
    CharacterRecords records,
    CharacterSaveHolds holds,
    CharacterExchanges exchanges,
    WorldSimulation simulation,
    CharacterWriteLedger writes,
    TimeProvider time) : ILeavingSaves
{
    private readonly Dictionary<Guid, CharacterRecord> _dirty = new();

    /// <summary>
    /// Records handed to <see cref="CharacterStore.SaveBatchAsync"/> whose save has not committed yet. They stay visible
    /// to <see cref="TryGetPending"/> so a re-select during the save never loads the stale row.
    /// </summary>
    private readonly Dictionary<Guid, CharacterRecord> _inFlight = new();

    /// <summary>
    /// A player is leaving the world: snapshots its record, inventory included, while its entity still holds the live
    /// position and health, so the next flush saves the state at leave.
    /// </summary>
    public void SnapshotOnLeave(PlayerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.MarkDirty(inventoryChanged: true);
        if (simulation.Entities.IsAlive(state.Entity) && simulation.Entities.HasTransform(state.Entity))
        {
            this.Snapshot(state, serializeInventory: true);
        }
    }

    /// <summary>
    /// Snapshots every player that is flagged, changed its inventory or moved at least 4px since its last save, then moves
    /// all dirty records into <paramref name="batch"/> and marks them in flight.
    /// </summary>
    public void CollectBatch(Dictionary<ulong, PlayerState>.ValueCollection players, List<CharacterRecord> batch)
    {
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(batch);
        foreach (PlayerState state in players)
        {
            if (this.NeedsSnapshot(state))
            {
                this.Snapshot(state, state.IsInventoryDirty);
                state.IsPersistenceDirty = false;
            }
        }

        if (_dirty.Count > 0)
        {
            foreach (KeyValuePair<Guid, CharacterRecord> kvp in _dirty)
            {
                if (holds.IsHeldOrOwedElsewhere(kvp.Key))
                {
                    continue;
                }

                batch.Add(kvp.Value);
                _inFlight[kvp.Key] = kvp.Value;
                writes.Begin(kvp.Key);
                exchanges.Collected(kvp.Value);
                _ = _dirty.Remove(kvp.Key);
            }
        }
    }

    /// <summary>Adds to <paramref name="unsaved"/> the characters whose newest state the store does not hold yet.</summary>
    public void AddUnsaved(Dictionary<ulong, PlayerState>.ValueCollection players, HashSet<Guid> unsaved)
    {
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(unsaved);
        foreach (PlayerState state in players)
        {
            if (this.NeedsSnapshot(state))
            {
                _ = unsaved.Add(state.SourceCharacter.Id);
            }
        }

        unsaved.UnionWith(_dirty.Keys);
        unsaved.UnionWith(_inFlight.Keys);
    }

    /// <summary>Drops the in-flight entries of a finished save. An entry replaced by a newer flush meanwhile is kept.</summary>
    public void Release(List<CharacterRecord> batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        for (int i = 0; i < batch.Count; i++)
        {
            CharacterRecord saved = batch[i];
            writes.End(saved.Id);
            if (_inFlight.TryGetValue(saved.Id, out CharacterRecord? current) && ReferenceEquals(current, saved))
            {
                _ = _inFlight.Remove(saved.Id);
            }

            exchanges.Released(saved);
        }
    }

    /// <summary>A save failed: queues its records again (unless a newer snapshot is already waiting) and releases them.</summary>
    public void Requeue(List<CharacterRecord> batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        for (int i = 0; i < batch.Count; i++)
        {
            CharacterRecord failed = batch[i];
            exchanges.Failed(failed.Id);

            // A record that was handed on (Discard) is no longer this world's to write.
            if (_inFlight.ContainsKey(failed.Id))
            {
                _ = _dirty.TryAdd(failed.Id, failed);
            }
        }

        this.Release(batch);
    }

    /// <summary>
    /// Gets the newest unsaved state of a character: built live when the character is in the world, otherwise the record
    /// waiting for the next save, otherwise the one being saved.
    /// </summary>
    public bool TryGetPending(Dictionary<ulong, PlayerState>.ValueCollection players, Guid characterId, out CharacterRecord? character)
    {
        ArgumentNullException.ThrowIfNull(players);
        foreach (PlayerState state in players)
        {
            if (state.SourceCharacter.Id == characterId)
            {
                character = records.Build(state, serializeInventory: true);
                return true;
            }
        }

        if (_dirty.TryGetValue(characterId, out CharacterRecord? cached))
        {
            character = cached;
            return true;
        }

        if (_inFlight.TryGetValue(characterId, out CharacterRecord? inFlight))
        {
            character = inFlight;
            return true;
        }

        character = null;
        return false;
    }

    /// <summary>
    /// Gets whether holding the character now could save its trade partner without it: a trade not yet in a batch, or a
    /// failed save waiting to be retried.
    /// </summary>
    public bool OwesSave(Guid characterId) => exchanges.OwesTrade(characterId) || _dirty.ContainsKey(characterId);

    /// <summary>
    /// Rewrites the record waiting to be saved for a player who has left. The result is a later state of the character
    /// and gets a later time, so a copy read before it is known as older.
    /// </summary>
    public bool TryPatchPending(Guid characterId, Func<CharacterRecord, CharacterRecord> patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        if (!_dirty.TryGetValue(characterId, out CharacterRecord? record))
        {
            return false;
        }

        _dirty[characterId] = patch(record) with { UpdatedAtUtc = writes.Stamp(time.GetUtcNow()) };
        return true;
    }

    /// <summary>
    /// Discards what waits or is being saved for <paramref name="characterId"/> when transferring to another world. Returns
    /// whether an exchange of the character was unsaved.
    /// </summary>
    public bool Discard(Guid characterId)
    {
        _ = _dirty.Remove(characterId);
        _ = _inFlight.Remove(characterId);
        return exchanges.Forget(characterId);
    }

    private bool NeedsSnapshot(PlayerState state) =>
        state.IsPersistenceDirty || state.IsInventoryDirty ||
        (simulation.Entities.IsAlive(state.Entity) &&
            simulation.Entities.HasTransform(state.Entity) &&
            Vector2.DistanceSquared(simulation.Entities.GetTransform(state.Entity).Position, state.LastSavedPosition) >= 16f);

    private void Snapshot(PlayerState state, bool serializeInventory)
    {
        CharacterRecord updated = records.Build(state, serializeInventory);
        state.SourceCharacter = updated;
        state.LastSavedPosition = new Vector2(updated.PositionX, updated.PositionY);
        state.IsInventoryDirty = false;
        _dirty[updated.Id] = updated;
    }
}
