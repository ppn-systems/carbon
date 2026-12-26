// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Persistence;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Economy.Bounties;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Bounties;

/// <summary>
/// The bounty progress of all worlds that share a bounty store, and the only class that loads and writes it: a character who
/// travels keeps their progress, also while it is being written or could not be written. A character's day is dropped once
/// they are in no world and the store has everything. Its lock is taken inside the world lock, never the other way round.
/// </summary>
internal sealed class BountyProgressBook
{
    private readonly IBountyStore _store;
    private readonly IBountyDealer _dealer;
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, Entry> _entries = new();

    // Rows of a day a board left, or whose write failed, still to be written.
    private readonly Dictionary<(Guid CharacterId, int DayNumber, byte SlotIndex), BountyProgressRecord> _unwritten = new();
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _hydrateLocks = new();
    private readonly ConcurrentDictionary<Guid, Task> _pendingHydrations = new();
    private readonly FlushTurns _flushes = new();

    // Only the one flush whose turn it is fills, writes and ends the batch.
    private readonly List<BountyProgressRecord> _batch = new();
    private readonly List<Entry> _writing = new();

    // Filled and emptied under the lock.
    private readonly List<BountyRow> _rows = new();

    public BountyProgressBook(IBountyStore store, IBountyDealer dealer)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(dealer);
        _store = store;
        _dealer = dealer;
    }

    /// <summary>
    /// Forgets the boards of earlier runs (boot). The day counter starts again with each run (ADR-077), so their rows would
    /// come back when its day numbers come round: none is kept but a board that holds a contract, which waits for its hunter.
    /// </summary>
    public Task ForgetEarlierRunsAsync(CancellationToken ct) => _store.DeleteBeforeDayAsync(int.MaxValue, ct);

    /// <summary>Loads the day of a character who entered <paramref name="world"/>, off the tick, so that no kill loads it.</summary>
    public void OnPlayerEntered(Guid characterId, object world, int today, ILogger logger)
    {
        lock (_gate)
        {
            Entry entry = this.GetOrCreateLocked(characterId);
            entry.Holder = world;
            if (entry.IsHydrating || entry.Day.IsLoaded)
            {
                return;
            }

            entry.IsHydrating = true;
        }

        _pendingHydrations[characterId] = this.HydrateInBackgroundAsync(characterId, today, logger);
    }

    /// <summary>
    /// Lets go of a character who left <paramref name="world"/>. Progress that is not in the store yet stays here, where the
    /// next world finds it, until a flush has written it.
    /// </summary>
    public void OnPlayerRemovedLocked(Guid characterId, object world)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(characterId, out Entry? entry) && ReferenceEquals(entry.Holder, world))
            {
                entry.Holder = null;
                this.DropIfSavedLocked(characterId);
            }
        }
    }

    /// <summary>Awaits the loads that entering players started.</summary>
    public async Task WaitForPendingHydrationsAsync()
    {
        foreach (KeyValuePair<Guid, Task> pending in _pendingHydrations)
        {
            await pending.Value.ConfigureAwait(false);
        }
    }

    /// <summary>Loads the day of a character if it is not here, and starts the day it should stand on.</summary>
    public async Task EnsureHydratedAsync(Guid characterId, int today, CancellationToken ct)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(characterId, out Entry? loaded) && !loaded.IsHydrating && loaded.Day.IsLoaded)
            {
                this.MoveLocked(characterId, loaded, today);
                return;
            }
        }

        SemaphoreSlim sem = _hydrateLocks.GetOrAdd(characterId, static _ => new SemaphoreSlim(1, 1));
        await sem.WaitAsync(ct).ConfigureAwait(false);
        bool filled = false;
        try
        {
            lock (_gate)
            {
                Entry entry = this.GetOrCreateLocked(characterId);
                if (!entry.IsHydrating && entry.Day.IsLoaded)
                {
                    filled = true;
                    return;
                }

                entry.IsHydrating = true;
            }

            IReadOnlyList<BountyProgressRecord> records = await _store.LoadBoardAsync(characterId, today, ct).ConfigureAwait(false);
            BountyRow[] rows = new BountyRow[records.Count];
            for (int i = 0; i < rows.Length; i++)
            {
                BountyProgressRecord record = records[i];
                rows[i] = new BountyRow(record.DayNumber, record.SlotIndex, record.State, record.Progress);
            }

            lock (_gate)
            {
                Entry entry = this.GetOrCreateLocked(characterId);
                entry.Day.Load(characterId, rows, today, _dealer);
                entry.IsHydrating = false;
                filled = true;

                // The character may have left while the rows were read.
                this.DropIfSavedLocked(characterId);
            }
        }
        finally
        {
            // A load that failed or was cancelled must not leave the entry loading: no kill would count in any world.
            if (!filled)
            {
                lock (_gate)
                {
                    if (_entries.TryGetValue(characterId, out Entry? unfilled))
                    {
                        unfilled.IsHydrating = false;
                        this.DropIfSavedLocked(characterId);
                    }
                }
            }

            _ = sem.Release();
        }
    }

    /// <summary>The board as a client of <paramref name="world"/> sees it, on the day it stands on.</summary>
    public (int DayNumber, byte TurnsUsed, BountyContractEntry[] Entries) Show(Guid characterId, object world, int today, long goldCap)
    {
        lock (_gate)
        {
            Entry entry = this.GetOrCreateLocked(characterId);
            entry.Holder = world;
            BountyDay day = entry.Day;
            if (day.IsLoaded && !entry.IsHydrating)
            {
                this.MoveLocked(characterId, entry, today);
            }

            return (day.IsLoaded ? day.Number : today, day.TurnsUsed, day.Offers(characterId, today, goldCap, _dealer));
        }
    }

    /// <summary>Accepts a contract of the day the request of <paramref name="today"/> was made on.</summary>
    public OpStatus Accept(Guid characterId, object world, int today, int slot)
    {
        lock (_gate)
        {
            return this.TryOpenLocked(characterId, world, today, out Entry? entry)
                ? this.EndActionLocked(characterId, entry, today, entry.Day.Accept(characterId, slot, _dealer))
                : OpStatus.Conflict;
        }
    }

    /// <summary>Gives up a contract.</summary>
    public OpStatus GiveUp(Guid characterId, object world, int today, int slot)
    {
        lock (_gate)
        {
            return this.TryOpenLocked(characterId, world, today, out Entry? entry)
                ? this.EndActionLocked(characterId, entry, today, entry.Day.GiveUp(slot))
                : OpStatus.Conflict;
        }
    }

    /// <summary>
    /// Claims a completed contract: <paramref name="pay"/> says whether it could be paid, and only then the slot opens. It
    /// runs under the book's lock, so that no other request sees the contract between the two.
    /// </summary>
    public OpStatus Claim<TState>(
        Guid characterId, object world, int today, int slot, TState state, Func<TState, BountyContractTemplate, OpStatus> pay)
    {
        lock (_gate)
        {
            if (!this.TryOpenLocked(characterId, world, today, out Entry? entry) || entry.Day.StateOf(slot) != BountySlotState.Completed)
            {
                return OpStatus.Conflict;
            }

            OpStatus paid = pay(state, entry.Day.Contract(slot));
            return paid == OpStatus.Ok ? this.EndActionLocked(characterId, entry, today, entry.Day.Claim(slot)) : paid;
        }
    }

    /// <summary>
    /// Counts a kill, on whatever day the board stands: an accepted contract waits for its hunter. Allocates nothing.
    /// </summary>
    public BountyKill CountKill(Guid characterId, ushort archetypeId)
    {
        lock (_gate)
        {
            return _entries.TryGetValue(characterId, out Entry? entry) && !entry.IsHydrating
                ? entry.Day.CountKill(archetypeId)
                : BountyKill.None;
        }
    }

    /// <summary>Writes what changed of every character.</summary>
    public Task FlushDirtyAsync(CancellationToken ct = default) =>
        _flushes.RunAsync(token => this.FlushAsync(only: null, token), ct);

    /// <summary>Writes what changed of one character, before they move to another world (ADR-050).</summary>
    public Task FlushCharacterDirtyAsync(Guid characterId, CancellationToken ct = default) =>
        _flushes.RunAsync(token => this.FlushAsync(characterId, token), ct);

    // A claim's flush, a transfer's and the periodic one of every world share a buffer, and an older row written after a
    // claimed one would pay the bounty again: one at a time.
    private async Task FlushAsync(Guid? only, CancellationToken ct)
    {
        lock (_gate)
        {
            this.DrainLocked(only);
        }

        int written = 0;
        try
        {
            for (int i = 0; i < _batch.Count; i++)
            {
                await _store.UpsertAsync(_batch[i], ct).ConfigureAwait(false);
                written++;
            }
        }
        finally
        {
            lock (_gate)
            {
                this.EndWriteLocked(written);
            }
        }
    }

    private async Task HydrateInBackgroundAsync(Guid characterId, int today, ILogger logger)
    {
        try
        {
            await this.EnsureHydratedAsync(characterId, today, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger.LogWarning(ex, "Background bounty hydration failed for character {CharacterId}.", characterId);
        }
        finally
        {
            _ = _pendingHydrations.TryRemove(characterId, out _);
        }
    }

    // A day that changed since the request was made leaves nothing to act on.
    private bool TryOpenLocked(Guid characterId, object world, int today, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Entry? entry)
    {
        if (!_entries.TryGetValue(characterId, out entry) || entry.IsHydrating || !entry.Day.StandsOn(today))
        {
            return false;
        }

        entry.Holder = world;
        return true;
    }

    // A board whose contract has ended goes on to today at once.
    private OpStatus EndActionLocked(Guid characterId, Entry entry, int today, bool done)
    {
        if (!done)
        {
            return OpStatus.Conflict;
        }

        this.MoveLocked(characterId, entry, today);
        return OpStatus.Ok;
    }

    private Entry GetOrCreateLocked(Guid characterId)
    {
        if (!_entries.TryGetValue(characterId, out Entry? entry))
        {
            entry = new Entry();
            _entries[characterId] = entry;
        }

        return entry;
    }

    // What the board leaves unsaved of the day it was on is staged, then it turns.
    private void MoveLocked(Guid characterId, Entry entry, int today)
    {
        _rows.Clear();
        if (!entry.Day.MoveTo(characterId, today, _dealer, _rows))
        {
            return;
        }

        for (int i = 0; i < _rows.Count; i++)
        {
            BountyProgressRecord record = Record(characterId, _rows[i]);
            _unwritten[(record.CharacterId, record.DayNumber, record.SlotIndex)] = record;
        }
    }

    private void DropIfSavedLocked(Guid characterId)
    {
        if (!_entries.TryGetValue(characterId, out Entry? entry) ||
            entry.Holder is not null || entry.IsHydrating || entry.IsWriting || entry.Day.HasChanges)
        {
            return;
        }

        foreach ((Guid owner, _, _) in _unwritten.Keys)
        {
            if (owner == characterId)
            {
                return;
            }
        }

        _ = _entries.Remove(characterId);

        // Not disposed: a board request may be waiting on it, and only a release wakes it.
        _ = _hydrateLocks.TryRemove(characterId, out _);
    }

    // Fills the batch with what is to be written, of one character or of all: staged rows first, then what the days list.
    private void DrainLocked(Guid? only)
    {
        _batch.Clear();
        _writing.Clear();
        foreach (KeyValuePair<(Guid CharacterId, int DayNumber, byte SlotIndex), BountyProgressRecord> staged in _unwritten)
        {
            if (only is null || staged.Key.CharacterId == only)
            {
                _batch.Add(staged.Value);
            }
        }

        for (int i = 0; i < _batch.Count; i++)
        {
            _ = _unwritten.Remove((_batch[i].CharacterId, _batch[i].DayNumber, _batch[i].SlotIndex));
            if (_entries.TryGetValue(_batch[i].CharacterId, out Entry? entry))
            {
                this.MarkWritingLocked(entry);
            }
        }

        if (only is { } one)
        {
            if (_entries.TryGetValue(one, out Entry? entry))
            {
                this.TakeLocked(one, entry);
            }

            return;
        }

        foreach (KeyValuePair<Guid, Entry> pair in _entries)
        {
            this.TakeLocked(pair.Key, pair.Value);
        }
    }

    private void TakeLocked(Guid characterId, Entry entry)
    {
        if (!entry.Day.HasChanges)
        {
            return;
        }

        _rows.Clear();
        entry.Day.TakeChanges(_rows);
        for (int i = 0; i < _rows.Count; i++)
        {
            _batch.Add(Record(characterId, _rows[i]));
        }

        this.MarkWritingLocked(entry);
    }

    private void MarkWritingLocked(Entry entry)
    {
        entry.IsWriting = true;
        _writing.Add(entry);
    }

    // Stages again what was not written, and drops the characters who are gone and saved.
    private void EndWriteLocked(int written)
    {
        // Last first, and never over a row that is already staged: that one is newer. A claim staged while the write was
        // under way must not be covered by the "completed" row that failed.
        for (int i = _batch.Count - 1; i >= written; i--)
        {
            BountyProgressRecord record = _batch[i];
            _ = _unwritten.TryAdd((record.CharacterId, record.DayNumber, record.SlotIndex), record);
        }

        for (int i = 0; i < _writing.Count; i++)
        {
            _writing[i].IsWriting = false;
        }

        for (int i = 0; i < _batch.Count; i++)
        {
            this.DropIfSavedLocked(_batch[i].CharacterId);
        }

        _writing.Clear();
        _batch.Clear();
    }

    private static BountyProgressRecord Record(Guid characterId, in BountyRow row) =>
        new(characterId, row.DayNumber, row.SlotIndex, row.State, row.Progress);

    private sealed class Entry
    {
        public BountyDay Day { get; } = new();

        public bool IsHydrating { get; set; }

        public bool IsWriting { get; set; }

        /// <summary>The world that has the character, or <see langword="null"/>.</summary>
        public object? Holder { get; set; }
    }
}
