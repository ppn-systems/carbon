// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Application.Data.Stores.Progression;
using Carbon.Application.World.Core.Persistence;
using Carbon.Contracts.Adventures.Rifts;

namespace Carbon.Application.World.Rift.Rewards;

/// <summary>
/// Rift progress and held rule pairs (ADR-106 D5, D9). The copy here is the one that counts while the server runs, so the
/// daily limit is judged on the tick without waiting for the store. Its gate is a leaf: nothing is called while it is held.
/// </summary>
internal sealed class RiftLedger
{
    private readonly RiftStore _store;
    private readonly System.Threading.Lock _gate = new();
    private readonly ChangedRows<RiftProgressRecord> _unsaved;
    private readonly Dictionary<Guid, RiftProgressRecord> _rows = [];
    private readonly Dictionary<Guid, HeldPair> _held = [];

    public RiftLedger(RiftStore store)
    {
        _store = store;
        _unsaved = new ChangedRows<RiftProgressRecord>(_gate);
    }

    /// <summary>Reads a character's row from the store and keeps the higher of both copies.</summary>
    public async Task LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        RiftProgressRecord stored = await _store.LoadAsync(characterId, ct).ConfigureAwait(false);
        lock (_gate)
        {
            RiftProgressRecord merged = _rows.GetValueOrDefault(characterId).Merge(in stored);
            _rows[characterId] = merged;

            // A row that waits to be saved is saved as it is now, never below what was just read.
            if (_unsaved.TryGet(characterId, out _))
            {
                _unsaved.Set(characterId, merged);
            }
        }
    }

    public RiftProgressRecord Get(Guid characterId)
    {
        lock (_gate)
        {
            return _rows.GetValueOrDefault(characterId);
        }
    }

    /// <summary>Records a cleared tier and takes one of the day's rewards.</summary>
    /// <returns>Whether a day's reward was taken, and whether it was the first clear: judged and raised in one step.</returns>
    public RiftClear RecordClear(Guid characterId, int tier, int day, int dailyLimit)
    {
        lock (_gate)
        {
            RiftProgressRecord row = _rows.GetValueOrDefault(characterId);
            int taken = row.TakenOn(day);
            bool pays = taken < dailyLimit && day >= row.Day;
            RiftProgressRecord merged = row.Merge(new RiftProgressRecord(tier, day, pays ? taken + 1 : taken));
            _rows[characterId] = merged;
            _unsaved.Set(characterId, merged);
            return new RiftClear(pays, tier > row.BestTier);
        }
    }

    /// <summary>Gets whether the character's row is not stored yet.</summary>
    public bool IsUnsaved(Guid characterId) => _unsaved.TryGet(characterId, out _);

    /// <summary>Gets the characters whose row is not stored yet.</summary>
    public HashSet<Guid> UnsavedIds()
    {
        HashSet<Guid> ids = [];
        _unsaved.CopyIdsTo(ids);
        return ids;
    }

    /// <summary>Stores every changed row; a row that fails stays queued for the next call.</summary>
    public Task SaveAsync(Action<Exception> onFailure, CancellationToken ct = default) => _unsaved.SaveAsync(_store.SaveAsync, onFailure, ct);

    /// <summary>
    /// The pair this offer must show: the leader's own held pair, or else the one drawn most recently among those the
    /// members hold.
    /// </summary>
    public bool TryGetHeld(
        Guid leaderId, IReadOnlyList<Guid> characterIds, DateTimeOffset now,
        out RiftModifier first, out RiftModifier second, out DateTimeOffset drawn)
    {
        lock (_gate)
        {
            if (!_held.TryGetValue(leaderId, out HeldPair best) || best.Until <= now)
            {
                best = default;
                for (int i = 0; i < characterIds.Count; i++)
                {
                    if (_held.TryGetValue(characterIds[i], out HeldPair held) && held.Until > now &&
                        (best.First == RiftModifier.None || held.Drawn > best.Drawn))
                    {
                        best = held;
                    }
                }
            }

            (first, second, drawn) = (best.First, best.Second, best.Drawn);
            return first != RiftModifier.None;
        }
    }

    /// <summary>
    /// Keeps the pair for those offered it until they clear a rift or the time is up, so declining, leaving or losing
    /// never rerolls it. A member who already holds a pair keeps that one. A pair passed on keeps the time it was
    /// rolled (<paramref name="drawn"/>), so it does not become newer.
    /// </summary>
    public void Hold(
        IReadOnlyList<Guid> characterIds, RiftModifier first, RiftModifier second, DateTimeOffset now, TimeSpan duration,
        DateTimeOffset? drawn = null)
    {
        lock (_gate)
        {
            for (int i = 0; i < characterIds.Count; i++)
            {
                if (!_held.TryGetValue(characterIds[i], out HeldPair held) || held.Until <= now)
                {
                    _held[characterIds[i]] = new HeldPair(first, second, drawn ?? now, now + duration);
                }
            }
        }
    }

    public void Release(Guid characterId)
    {
        lock (_gate)
        {
            _ = _held.Remove(characterId);
        }
    }

    private readonly record struct HeldPair(RiftModifier First, RiftModifier Second, DateTimeOffset Drawn, DateTimeOffset Until);
}
