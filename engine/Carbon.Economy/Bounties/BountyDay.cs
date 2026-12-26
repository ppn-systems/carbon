// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Items;

namespace Carbon.Economy.Bounties;

/// <summary>
/// One day of one hero's bounty board (ADR-077): the contracts, the progress and the turns. It has no lock, no clock and no
/// store; its owner tells it the day and writes the rows it lists as changed.
/// </summary>
public sealed class BountyDay
{
    /// <summary>Number of contract slots of the board.</summary>
    public const int SlotCount = BountyTierCatalog.TierCount;

    /// <summary>Most contracts a character may accept in one day.</summary>
    public const byte MaxTurns = BountyTierCatalog.MaxDailyTurns;

    private readonly (BountySlotState State, ushort Progress)[] _slots = new (BountySlotState, ushort)[SlotCount];
    private readonly BountyContractTemplate[] _contracts = new BountyContractTemplate[SlotCount];
    private byte _acceptedSlots;
    private byte _changedSlots;
    private bool _boardChanged;

    /// <summary>Gets the day the board shows, zero until it is loaded.</summary>
    public int Number { get; private set; }

    /// <summary>Gets the stamp the day's contracts were rolled with.</summary>
    public ushort Stamp { get; private set; }

    /// <summary>Gets the turns used on this day.</summary>
    public byte TurnsUsed { get; private set; }

    /// <summary>Gets whether the board holds a day.</summary>
    public bool IsLoaded => this.Number > 0;

    /// <summary>Gets whether something is not listed by <see cref="TakeChanges"/> yet.</summary>
    public bool HasChanges => _changedSlots != 0 || _boardChanged;

    /// <summary>Gets whether a contract is accepted, or completed and not claimed.</summary>
    public bool HoldsContract
    {
        get
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (BountySlotStates.Holds(_slots[i].State))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Whether the board stands on the day it should on <paramref name="today"/>: the day its contract was taken, and without
    /// one today.
    /// </summary>
    public bool StandsOn(int today) => this.HoldsContract || this.Number == today;

    /// <summary>The state of the contract in <paramref name="slot"/>.</summary>
    public BountySlotState StateOf(int slot) => _slots[slot].State;

    /// <summary>The contract dealt in <paramref name="slot"/>.</summary>
    public BountyContractTemplate Contract(int slot) => _contracts[slot];

    /// <summary>Puts the stored rows of one day on the board; without rows it is a new board of <paramref name="today"/>.</summary>
    public void Load(Guid characterId, IReadOnlyList<BountyRow> rows, int today, IBountyDealer dealer)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(dealer);
        this.Empty(rows.Count > 0 ? rows[0].DayNumber : today);
        this.Stamp = 0;

        // Slot rows and the turn counter row are written one at a time, the counter last: a stop between them leaves
        // turns that only the slot rows show.
        byte turnsInSlots = 0;
        bool hasTurnsRow = false;
        ushort heldTarget = 0;
        ushort heldCount = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            BountyRow row = rows[i];
            if (row.SlotIndex == BountyBoardRows.TurnsUsed)
            {
                this.TurnsUsed = (byte)Math.Min(byte.MaxValue, (int)row.Progress);
                hasTurnsRow = true;
            }
            else if (row.SlotIndex == BountyBoardRows.RollStamp)
            {
                this.Stamp = row.Progress;
            }
            else if (row.SlotIndex == BountyBoardRows.HeldTarget)
            {
                heldTarget = row.Progress;
            }
            else if (row.SlotIndex == BountyBoardRows.HeldCount)
            {
                heldCount = row.Progress;
            }
            else if (row.SlotIndex < SlotCount)
            {
                if (row.State != BountySlotState.Available)
                {
                    turnsInSlots++;
                }

                _slots[row.SlotIndex] = (row.State, row.State == BountySlotState.Available ? (ushort)0 : row.Progress);
                if (row.State == BountySlotState.Accepted)
                {
                    _acceptedSlots |= (byte)(1 << row.SlotIndex);
                }
            }
        }

        if (!hasTurnsRow && turnsInSlots > this.TurnsUsed)
        {
            this.TurnsUsed = turnsInSlots;
        }

        if (this.Stamp == 0)
        {
            this.Stamp = dealer.StampFor(this.Number);
        }

        dealer.FillCharacterContracts(characterId, this.Number, Math.Max(1, (int)this.TurnsUsed), this.Stamp, _contracts);
        for (int i = 0; heldTarget != 0 && heldCount != 0 && i < SlotCount; i++)
        {
            if (BountySlotStates.Holds(_slots[i].State))
            {
                _contracts[i] = dealer.AsAccepted(i, _contracts[i], heldTarget, heldCount);
            }
        }
    }

    /// <summary>
    /// Starts the day the board should show on <paramref name="today"/>, if it shows another. What is not saved of the day it
    /// leaves goes to <paramref name="handedOver"/> first. Returns whether a new day began.
    /// </summary>
    public bool MoveTo(Guid characterId, int today, IBountyDealer dealer, List<BountyRow> handedOver)
    {
        ArgumentNullException.ThrowIfNull(dealer);
        ArgumentNullException.ThrowIfNull(handedOver);
        if (this.StandsOn(today))
        {
            return false;
        }

        // A board ahead of today is left from an earlier run, whose day comes round again: leave nothing of it to load.
        if (this.Number > today)
        {
            this.TurnsUsed = 0;
            this.Stamp = 0;
            _boardChanged = true;
        }

        this.TakeChanges(handedOver);
        this.Empty(today);
        this.Stamp = dealer.StampFor(today);
        dealer.FillCharacterContracts(characterId, today, 1, this.Stamp, _contracts);
        return true;
    }

    /// <summary>Uses a turn to accept the contract in <paramref name="slot"/>; false when it cannot be taken.</summary>
    public bool Accept(Guid characterId, int slot, IBountyDealer dealer)
    {
        ArgumentNullException.ThrowIfNull(dealer);
        if (this.HoldsContract || this.TurnsUsed >= MaxTurns || _slots[slot].State != BountySlotState.Available)
        {
            return false;
        }

        this.TurnsUsed++;
        _boardChanged = true;
        dealer.FillCharacterContracts(characterId, this.Number, this.TurnsUsed, this.Stamp, _contracts);
        _slots[slot] = (BountySlotState.Accepted, 0);
        _acceptedSlots |= (byte)(1 << slot);
        _changedSlots |= (byte)(1 << slot);
        return true;
    }

    /// <summary>Gives up a held contract; the turn stays spent.</summary>
    public bool GiveUp(int slot)
    {
        if (!BountySlotStates.Holds(_slots[slot].State))
        {
            return false;
        }

        this.Open(slot);
        return true;
    }

    /// <summary>Whether the contract of the slot is completed and waits to be paid.</summary>
    public bool CanClaim(int slot) => _slots[slot].State == BountySlotState.Completed;

    /// <summary>Opens the slot of a completed contract, once it is paid.</summary>
    public bool Claim(int slot)
    {
        if (!this.CanClaim(slot))
        {
            return false;
        }

        this.Open(slot);
        return true;
    }

    /// <summary>Counts a kill for the accepted contracts that name <paramref name="archetypeId"/>. Allocates nothing.</summary>
    public BountyKill CountKill(ushort archetypeId)
    {
        BountyKill result = BountyKill.None;
        for (int i = 0; _acceptedSlots != 0 && i < SlotCount; i++)
        {
            byte bit = (byte)(1 << i);
            if ((_acceptedSlots & bit) == 0 || _contracts[i].TargetId != archetypeId)
            {
                continue;
            }

            ushort required = _contracts[i].RequiredCount;
            ushort progress = (ushort)Math.Min(required, _slots[i].Progress + 1);
            _slots[i].Progress = progress;
            _changedSlots |= bit;
            if (progress >= required)
            {
                _slots[i].State = BountySlotState.Completed;
                _acceptedSlots &= (byte)~bit;
                result = BountyKill.Completed;
            }
            else if (result == BountyKill.None)
            {
                result = BountyKill.Counted;
            }
        }

        return result;
    }

    /// <summary>Adds the rows that changed to <paramref name="into"/> and counts them as handed over.</summary>
    public void TakeChanges(List<BountyRow> into)
    {
        ArgumentNullException.ThrowIfNull(into);
        // The stamp goes before the contract it rolled, and the turn counter after its slots.
        if (_boardChanged)
        {
            into.Add(this.BoardRow(BountyBoardRows.RollStamp, this.Stamp));

            // Before the slot that says the contract is accepted: a stop between them leaves it to be accepted again.
            for (int i = 0; i < SlotCount; i++)
            {
                if (BountySlotStates.Holds(_slots[i].State))
                {
                    into.Add(this.BoardRow(BountyBoardRows.HeldTarget, _contracts[i].TargetId));
                    into.Add(this.BoardRow(BountyBoardRows.HeldCount, _contracts[i].RequiredCount));
                }
            }
        }

        for (byte i = 0; i < SlotCount; i++)
        {
            if ((_changedSlots & (1 << i)) != 0)
            {
                into.Add(new BountyRow(this.Number, i, _slots[i].State, _slots[i].Progress));
            }
        }

        if (_boardChanged)
        {
            into.Add(this.BoardRow(BountyBoardRows.TurnsUsed, this.TurnsUsed));
            _boardChanged = false;
        }

        _changedSlots = 0;
    }

    /// <summary>
    /// The board as a client sees it, paying at most <paramref name="goldCap"/> gold. An open slot shows the most it can pay
    /// and hides its target: the roll stays hidden until the claim. A board that is not loaded shows <paramref name="today"/>.
    /// </summary>
    public BountyContractEntry[] Offers(Guid characterId, int today, long goldCap, IBountyDealer dealer)
    {
        ArgumentNullException.ThrowIfNull(dealer);
        if (!this.IsLoaded)
        {
            dealer.FillCharacterContracts(characterId, today, 1, dealer.StampFor(today), _contracts);
        }

        BountyContractEntry[] entries = new BountyContractEntry[SlotCount];
        for (byte i = 0; i < SlotCount; i++)
        {
            BountyTierSpec spec = BountyTierCatalog.ForSlot(i);
            BountyContractTemplate contract = _contracts[i];
            (BountySlotState state, ushort progress) = _slots[i];
            bool open = state == BountySlotState.Available;
            entries[i] = new BountyContractEntry(
                i,
                // The kind of an offer follows the hidden species' home, so only the slot's own kind goes out.
                open ? spec.ObjectiveKind : contract.ObjectiveKind,
                state,
                open ? (ushort)0 : contract.TargetId,
                open ? (ushort)0 : contract.RequiredCount,
                open ? (ushort)0 : Math.Min(progress, contract.RequiredCount),
                (int)Math.Min(spec.MaxGold, goldCap),
                RewardPotential: 0UL,
                RewardItemId: 0,
                RewardItemCount: 0,
                spec.MaxDiamonds);
        }

        return entries;
    }

    private BountyRow BoardRow(byte row, ushort value) => new(this.Number, row, BountySlotState.Available, value);

    private void Open(int slot)
    {
        _slots[slot] = (BountySlotState.Available, 0);
        _acceptedSlots &= (byte)~(1 << slot);
        _changedSlots |= (byte)(1 << slot);
    }

    private void Empty(int day)
    {
        Array.Clear(_slots);
        _acceptedSlots = 0;
        this.TurnsUsed = 0;
        this.Number = day;
    }
}
