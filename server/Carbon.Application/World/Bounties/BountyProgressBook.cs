// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Bounties;
using Carbon.Application.World.Persistence;
using Carbon.Contracts.Items;

namespace Carbon.Application.World.Bounties;

/// <summary>
/// The bounty progress in memory, one book for all worlds that share a bounty store: a character who travels keeps their
/// progress, also while it is being written or could not be written. A character's entry is dropped once they are in no
/// world and the store has everything. Members named <c>Locked</c> and the state they reach need <see cref="Gate"/>.
/// </summary>
internal sealed class BountyProgressBook
{
    // Only the one flush whose turn it is fills, writes and ends the batch.
    private readonly List<Character> _writing = new();

    public Lock Gate { get; } = new();

    public Dictionary<Guid, Character> States { get; } = new();

    /// <summary>Rows of a day the board left, or whose write failed, still to be written.</summary>
    public Dictionary<(Guid CharacterId, int DayNumber, byte SlotIndex), BountyProgressRecord> Dirty { get; } = new();

    public ConcurrentDictionary<Guid, SemaphoreSlim> HydrateLocks { get; } = new();

    public ConcurrentDictionary<Guid, Task> PendingHydrations { get; } = new();

    public FlushTurns Flushes { get; } = new();

    public List<BountyProgressRecord> Batch { get; } = new();

    public bool HasDirtySlots { get; set; }

    public Character GetOrCreateLocked(Guid characterId)
    {
        if (!this.States.TryGetValue(characterId, out Character? state))
        {
            state = new Character();
            this.States[characterId] = state;
        }

        return state;
    }

    public void StageDirtyLocked(BountyProgressRecord record)
    {
        this.Dirty[(record.CharacterId, record.DayNumber, record.SlotIndex)] = record;
        this.HasDirtySlots = true;
    }

    public void DropIfSavedLocked(Guid characterId)
    {
        if (!this.States.TryGetValue(characterId, out Character? state) ||
            state.Holder is not null || state.IsHydrating || state.IsWriting || state.DirtySlotMask != 0 || state.MetaDirty)
        {
            return;
        }

        foreach ((Guid owner, _, _) in this.Dirty.Keys)
        {
            if (owner == characterId)
            {
                return;
            }
        }

        _ = this.States.Remove(characterId);

        // Not disposed: a board request may be waiting on it, and only a release wakes it.
        _ = this.HydrateLocks.TryRemove(characterId, out _);
    }

    /// <summary>Fills <see cref="Batch"/> with what is to be written, of one character or of all.</summary>
    public void DrainDirtyLocked(Guid? only)
    {
        this.Batch.Clear();
        _writing.Clear();
        if (!this.HasDirtySlots)
        {
            return;
        }

        foreach (KeyValuePair<(Guid CharacterId, int DayNumber, byte SlotIndex), BountyProgressRecord> kvp in this.Dirty)
        {
            if (only is null || kvp.Key.CharacterId == only)
            {
                this.Batch.Add(kvp.Value);
            }
        }

        for (int i = 0; i < this.Batch.Count; i++)
        {
            _ = this.Dirty.Remove((this.Batch[i].CharacterId, this.Batch[i].DayNumber, this.Batch[i].SlotIndex));
            if (this.States.TryGetValue(this.Batch[i].CharacterId, out Character? staged))
            {
                this.MarkWritingLocked(staged);
            }
        }

        if (only is { } one)
        {
            if (this.States.TryGetValue(one, out Character? state))
            {
                this.DrainLocked(one, state);
            }

            return;
        }

        foreach (KeyValuePair<Guid, Character> kvp in this.States)
        {
            this.DrainLocked(kvp.Key, kvp.Value);
        }

        this.HasDirtySlots = false;
    }

    /// <summary>Stages again what was not written, and drops the characters who are gone and saved.</summary>
    public void EndWriteLocked(int written)
    {
        // Last first, and never over a row that is already staged: that one is newer. A claim staged while the write was
        // under way must not be covered by the "completed" row that failed.
        for (int i = this.Batch.Count - 1; i >= written; i--)
        {
            BountyProgressRecord unwritten = this.Batch[i];
            _ = this.Dirty.TryAdd((unwritten.CharacterId, unwritten.DayNumber, unwritten.SlotIndex), unwritten);
            this.HasDirtySlots = true;
        }

        for (int i = 0; i < _writing.Count; i++)
        {
            _writing[i].IsWriting = false;
        }

        for (int i = 0; i < this.Batch.Count; i++)
        {
            this.DropIfSavedLocked(this.Batch[i].CharacterId);
        }

        _writing.Clear();
        this.Batch.Clear();
    }

    /// <summary>Stages what of the character's board is not saved, before the board turns to another day.</summary>
    public void StageLocked(Guid characterId, Character state)
    {
        List<BountyProgressRecord> unsaved = new();
        TakeUnsaved(characterId, state, unsaved);
        for (int i = 0; i < unsaved.Count; i++)
        {
            this.StageDirtyLocked(unsaved[i]);
        }
    }

    private void MarkWritingLocked(Character state)
    {
        state.IsWriting = true;
        _writing.Add(state);
    }

    private void DrainLocked(Guid characterId, Character state)
    {
        if (state.DirtySlotMask == 0 && !state.MetaDirty)
        {
            return;
        }

        TakeUnsaved(characterId, state, this.Batch);
        this.MarkWritingLocked(state);
    }

    // The stamp goes before the contract it rolled, and the turn counter after its slots.
    private static void TakeUnsaved(Guid characterId, Character state, List<BountyProgressRecord> into)
    {
        if (state.MetaDirty)
        {
            into.Add(BoardRow(characterId, state, BountyBoardRows.RollStamp, state.RollStamp));

            // Before the slot that says the contract is accepted: a stop between them leaves it to be accepted again.
            for (int i = 0; i < BountyService.DailySlotCount; i++)
            {
                if (BountyProgressRecord.Holds(state.Slots[i].State))
                {
                    into.Add(BoardRow(characterId, state, BountyBoardRows.HeldTarget, state.Templates[i].TargetId));
                    into.Add(BoardRow(characterId, state, BountyBoardRows.HeldCount, state.Templates[i].RequiredCount));
                }
            }
        }

        for (byte i = 0; i < BountyService.DailySlotCount; i++)
        {
            if ((state.DirtySlotMask & (1 << i)) != 0)
            {
                into.Add(new BountyProgressRecord(characterId, state.BoardDay, i, state.Slots[i].State, state.Slots[i].Progress));
            }
        }

        if (state.MetaDirty)
        {
            into.Add(BoardRow(characterId, state, BountyBoardRows.TurnsUsed, state.DailyTurnsUsed));
            state.MetaDirty = false;
        }

        state.DirtySlotMask = 0;
    }

    private static BountyProgressRecord BoardRow(Guid characterId, Character state, byte row, ushort value) =>
        new(characterId, state.BoardDay, row, BountySlotState.Available, value);

    internal struct SlotState
    {
        public BountySlotState State;
        public ushort Progress;
    }

    internal sealed class Character
    {
        public readonly SlotState[] Slots = new SlotState[BountyService.DailySlotCount];
        public readonly BountyContractTemplate[] Templates = new BountyContractTemplate[BountyService.DailySlotCount];
        /// <summary>The day the board shows, zero until it is loaded.</summary>
        public int BoardDay;
        public ushort RollStamp;
        public byte DailyTurnsUsed;
        public byte AcceptedSlotMask;
        public byte DirtySlotMask;
        public bool MetaDirty;
        public bool IsHydrating;
        public bool IsWriting;

        /// <summary>The world's coordinator that has the character, or <see langword="null"/>.</summary>
        public object? Holder;

        public bool HoldsContract
        {
            get
            {
                for (int i = 0; i < this.Slots.Length; i++)
                {
                    if (BountyProgressRecord.Holds(this.Slots[i].State))
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>Empties the board for <paramref name="day"/>.</summary>
        public void Clear(int day)
        {
            Array.Clear(this.Slots);
            this.DailyTurnsUsed = 0;
            this.AcceptedSlotMask = 0;
            this.BoardDay = day;
        }
    }
}
