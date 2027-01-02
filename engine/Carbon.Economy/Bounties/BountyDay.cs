// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Economy.Config;

namespace Carbon.Economy.Bounties;

/// <summary>
/// One day of one hero's bounty board (ADR-077): the contracts, the turns and the one contract it can hold. It has no lock,
/// no clock and no store; its owner tells it the day and saves the state it gives while it has changes.
/// </summary>
public sealed class BountyDay
{
    /// <summary>Number of contract slots of the board.</summary>
    public const int SlotCount = BountyTierCatalog.TierCount;

    /// <summary>Most contracts a character may accept in one day.</summary>
    public const byte MaxTurns = BountyTierCatalog.MaxDailyTurns;

    private const int NoSlot = -1;

    private readonly BountyContractTemplate[] _contracts = new BountyContractTemplate[SlotCount];
    private int _held = NoSlot;
    private ushort _progress;

    /// <summary>Gets the day the board shows, zero until it is loaded.</summary>
    public int Number { get; private set; }

    /// <summary>Gets the stamp the day's contracts were rolled with.</summary>
    public ushort Stamp { get; private set; }

    /// <summary>Gets the turns used on this day.</summary>
    public byte TurnsUsed { get; private set; }

    /// <summary>Gets whether the board holds a day.</summary>
    public bool IsLoaded => this.Number > 0;

    /// <summary>Gets whether the board is not saved as it is.</summary>
    public bool HasChanges { get; private set; }

    /// <summary>Gets whether a contract is accepted, or completed and not claimed.</summary>
    public bool HoldsContract => _held != NoSlot;

    /// <summary>
    /// Whether the board stands on the day it should on <paramref name="today"/>: the day its contract was taken, and without
    /// one today.
    /// </summary>
    public bool StandsOn(int today) => Stands(this.HoldsContract, this.Number, today);

    /// <summary>The state of the contract in <paramref name="slot"/>.</summary>
    public BountySlotState StateOf(int slot) =>
        slot != _held ? BountySlotState.Available
        : this.Finished ? BountySlotState.Completed
        : BountySlotState.Accepted;

    /// <summary>The contract dealt in <paramref name="slot"/>.</summary>
    public BountyContractTemplate Contract(int slot) => _contracts[slot];

    /// <summary>
    /// Puts the stored board on, if it still stands on <paramref name="today"/>; else, or without one, it is a new board of
    /// today.
    /// </summary>
    public void Load(Guid characterId, BountyBoardState? stored, int today, IBountyDealer dealer)
    {
        ArgumentNullException.ThrowIfNull(dealer);
        BountyBoardState board = stored is { } kept && Stands(kept.Held is not null, kept.DayNumber, today)
            ? kept
            : new BountyBoardState(today, 0, 0, null);
        this.Empty(board.DayNumber);
        this.TurnsUsed = board.TurnsUsed;
        this.Stamp = board.Stamp != 0 ? board.Stamp : dealer.StampFor(this.Number);
        dealer.FillCharacterContracts(characterId, this.Number, Math.Max(1, (int)this.TurnsUsed), this.Stamp, _contracts);
        if (board.Held is { } held && held.SlotIndex < SlotCount)
        {
            _held = held.SlotIndex;
            _contracts[_held] = dealer.AsAccepted(_held, _contracts[_held], held.TargetId, held.RequiredCount);
            _progress = Math.Min(held.Progress, held.RequiredCount);
        }
    }

    /// <summary>
    /// Starts the day the board should show on <paramref name="today"/>, if it shows another. Returns whether a new day
    /// began.
    /// </summary>
    public bool MoveTo(Guid characterId, int today, IBountyDealer dealer)
    {
        ArgumentNullException.ThrowIfNull(dealer);
        if (this.StandsOn(today))
        {
            return false;
        }

        // A board ahead of today is left from an earlier run, whose day comes round again: it must not be loaded again.
        this.HasChanges |= this.Number > today;
        this.Empty(today);
        this.Stamp = dealer.StampFor(today);
        dealer.FillCharacterContracts(characterId, today, 1, this.Stamp, _contracts);
        return true;
    }

    /// <summary>Uses a turn to accept the contract in <paramref name="slot"/>; false when it cannot be taken.</summary>
    public bool Accept(Guid characterId, int slot, IBountyDealer dealer)
    {
        ArgumentNullException.ThrowIfNull(dealer);
        if (this.HoldsContract || this.TurnsUsed >= MaxTurns)
        {
            return false;
        }

        this.TurnsUsed++;
        dealer.FillCharacterContracts(characterId, this.Number, this.TurnsUsed, this.Stamp, _contracts);
        _held = slot;
        _progress = 0;
        this.HasChanges = true;
        return true;
    }

    /// <summary>Gives up a held contract; the turn stays spent.</summary>
    public bool GiveUp(int slot)
    {
        if (!this.HoldsContract || slot != _held)
        {
            return false;
        }

        this.Open();
        return true;
    }

    /// <summary>Whether the contract of the slot is completed and waits to be paid.</summary>
    public bool CanClaim(int slot) => this.StateOf(slot) == BountySlotState.Completed;

    /// <summary>Opens the slot of a completed contract, once it is paid.</summary>
    public bool Claim(int slot)
    {
        if (!this.CanClaim(slot))
        {
            return false;
        }

        this.Open();
        return true;
    }

    /// <summary>Counts a kill for the accepted contract, if it names <paramref name="archetypeId"/>. Allocates nothing.</summary>
    public BountyKill CountKill(ushort archetypeId)
    {
        if (!this.HoldsContract || _contracts[_held].TargetId != archetypeId || this.Finished)
        {
            return BountyKill.None;
        }

        _progress++;
        this.HasChanges = true;
        return this.Finished ? BountyKill.Completed : BountyKill.Counted;
    }

    /// <summary>The board as it is to be saved; it has no changes after.</summary>
    public BountyBoardState TakeState()
    {
        this.HasChanges = false;
        BountyHeldContract? held = this.HoldsContract
            ? new BountyHeldContract((byte)_held, _contracts[_held].TargetId, _contracts[_held].RequiredCount, _progress)
            : null;
        return new BountyBoardState(this.Number, this.Stamp, this.TurnsUsed, held);
    }

    /// <summary>A taken state could not be saved: the board, as it is by now, is still changed.</summary>
    public void KeepUnsaved() => this.HasChanges = true;

    /// <summary>
    /// The board as a client sees it: each slot pays at most the gold its rank pays a character of <paramref name="stage"/>
    /// (<paramref name="limits"/>; without them, all of it). An open slot shows the most it can pay and hides its target: the
    /// roll stays hidden until the claim. A board that is not loaded shows <paramref name="today"/>.
    /// </summary>
    public BountyContractEntry[] Offers(Guid characterId, int today, BountyConfig? limits, int stage, IBountyDealer dealer)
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
            BountySlotState state = this.StateOf(i);
            bool open = state == BountySlotState.Available;
            entries[i] = new BountyContractEntry(
                i,
                // The kind of an offer follows the hidden species' home, so only the slot's own kind goes out.
                open ? spec.ObjectiveKind : contract.ObjectiveKind,
                state,
                open ? (ushort)0 : contract.TargetId,
                open ? (ushort)0 : contract.RequiredCount,
                open ? (ushort)0 : _progress,
                (int)Math.Min(spec.MaxGold, limits?.GetGoldCap(stage, i) ?? long.MaxValue),
                RewardPotential: 0UL,
                RewardItemId: 0,
                RewardItemCount: 0,
                spec.MaxDiamonds);
        }

        return entries;
    }

    // Of the held contract; ask only while one is held.
    private bool Finished => _progress >= _contracts[_held].RequiredCount;

    private static bool Stands(bool holds, int day, int today) => holds || day == today;

    private void Open()
    {
        _held = NoSlot;
        _progress = 0;
        this.HasChanges = true;
    }

    private void Empty(int day)
    {
        _held = NoSlot;
        _progress = 0;
        this.TurnsUsed = 0;
        this.Number = day;
    }
}
