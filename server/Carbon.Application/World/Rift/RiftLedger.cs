// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Items;

namespace Carbon.Application.World.Rift;

/// <summary>
/// Rift progress and held rule pairs (ADR-106 D5, D9). The copy here is the one that counts while the server runs, so the
/// daily limit is judged on the tick without waiting for the store. Its gate is a leaf: nothing is called while it is held.
/// </summary>
internal sealed class RiftLedger(IRiftStore store)
{
    private readonly System.Threading.Lock _gate = new();
    private readonly Dictionary<Guid, RiftProgressRecord> _rows = [];
    private readonly HashSet<Guid> _unsaved = [];
    private readonly Dictionary<Guid, HeldPair> _held = [];

    /// <summary>Reads a character's row from the store and keeps the higher of both copies.</summary>
    public async Task LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        RiftProgressRecord stored = await store.LoadAsync(characterId, ct).ConfigureAwait(false);
        lock (_gate)
        {
            _rows[characterId] = _rows.GetValueOrDefault(characterId).Merge(in stored);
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
            _rows[characterId] = row.Merge(new RiftProgressRecord(tier, day, pays ? taken + 1 : taken));
            _ = _unsaved.Add(characterId);
            return new RiftClear(pays, tier > row.BestTier);
        }
    }

    /// <summary>Gets whether the character's row is not stored yet.</summary>
    public bool IsUnsaved(Guid characterId)
    {
        lock (_gate)
        {
            return _unsaved.Contains(characterId);
        }
    }

    public bool HasUnsaved
    {
        get
        {
            lock (_gate)
            {
                return _unsaved.Count > 0;
            }
        }
    }

    /// <summary>Stores every changed row; a row that fails stays queued for the next call.</summary>
    public async Task SaveAsync(Action<Exception> onFailure, CancellationToken ct = default)
    {
        Guid[] ids;
        lock (_gate)
        {
            ids = [.. _unsaved];
        }

        foreach (Guid id in ids)
        {
            RiftProgressRecord row = this.Get(id);
            try
            {
                await store.SaveAsync(id, row, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                onFailure(ex);
                continue;
            }

            lock (_gate)
            {
                if (_rows.GetValueOrDefault(id) == row)
                {
                    _ = _unsaved.Remove(id);
                }
            }
        }
    }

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
