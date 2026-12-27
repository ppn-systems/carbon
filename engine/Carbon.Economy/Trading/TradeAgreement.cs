// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Items.Exchange.C2S;
using Carbon.Items.Containers;

namespace Carbon.Economy.Trading;

/// <summary>
/// The phases and offers of a trade between side 0, who asked, and side 1, who was asked (ADR-059): Requested → Open on
/// accept, Open → Locked once both sides lock the current revision, Confirm only after the countdown, and any offer change
/// or unlock drops back to Open with a new revision.
/// </summary>
/// <param name="startTick">The tick the request was sent.</param>
/// <param name="requestTimeoutTicks">How long the request waits for an answer.</param>
/// <param name="confirmDelayTicks">The countdown between both locks and Confirm opening.</param>
public sealed class TradeAgreement(ulong startTick, ulong requestTimeoutTicks, ulong confirmDelayTicks)
{
    /// <summary>Most item lines one side may offer.</summary>
    public const int MaxLines = SetPlayerTradeOffer.MaxItems;

    /// <summary>Seconds between both offers locking and Confirm opening; any change restarts it.</summary>
    public const float ConfirmCountdownSeconds = 3f;

    private readonly TradeOffer[] _offers = [new(), new()];
    private readonly bool[] _locked = new bool[2];
    private readonly bool[] _confirmed = new bool[2];

    /// <summary>Gets where the trade stands.</summary>
    public PlayerTradePhase Phase { get; private set; } = PlayerTradePhase.Requested;

    /// <summary>Gets the tick both offers became locked (start of the confirm countdown).</summary>
    public ulong LockedTick { get; private set; }

    /// <summary>Gets the offer revision; raised by every offer change.</summary>
    public uint Revision { get; private set; } = 1;

    /// <summary>Gets whether the trade is accepted and not yet closed (offers, locks and confirms are taken).</summary>
    public bool IsRunning => this.Phase is PlayerTradePhase.Open or PlayerTradePhase.Locked;

    /// <summary>Gets the first tick Confirm is taken, once both offers are locked.</summary>
    public ulong ConfirmOpensAt => this.LockedTick + confirmDelayTicks;

    /// <summary>Gets whether both sides confirmed, so the swap runs.</summary>
    public bool IsConfirmedByBoth => _confirmed[0] && _confirmed[1];

    /// <summary>Gets what <paramref name="side"/> (0 or 1) offers.</summary>
    public TradeOffer OfferOf(int side) => _offers[side];

    /// <summary>Gets whether <paramref name="side"/> locked its offer.</summary>
    public bool IsLocked(int side) => _locked[side];

    /// <summary>Gets whether <paramref name="side"/> confirmed.</summary>
    public bool IsConfirmed(int side) => _confirmed[side];

    /// <summary>Gets whether the request is still unanswered and has waited too long.</summary>
    public bool HasRequestExpired(ulong now) => this.Phase == PlayerTradePhase.Requested && now - startTick >= requestTimeoutTicks;

    /// <summary>The invited player accepted: a request becomes an open trade.</summary>
    public void Accept()
    {
        if (this.Phase == PlayerTradePhase.Requested)
        {
            this.Phase = PlayerTradePhase.Open;
        }
    }

    /// <summary>Replaces one side's whole offer; both locks and confirmations drop and the revision rises.</summary>
    public void ReplaceOffer(int side, long gold, ReadOnlySpan<PlayerTradeLine> lines)
    {
        _offers[side].Replace(gold, lines);
        this.Unlock();
        this.Revision++;
    }

    /// <summary>
    /// Locks <paramref name="side"/>'s offer as shown at <paramref name="revision"/>; the second lock starts the confirm
    /// countdown at <paramref name="now"/>.
    /// </summary>
    /// <returns><see langword="false"/> when the window showed an older revision.</returns>
    public bool TryLock(int side, uint revision, ulong now)
    {
        if (revision != this.Revision)
        {
            return false;
        }

        _locked[side] = true;
        if (_locked[0] && _locked[1] && this.Phase == PlayerTradePhase.Open)
        {
            this.Phase = PlayerTradePhase.Locked;
            this.LockedTick = now;
        }

        return true;
    }

    /// <summary>Clears both locks and confirmations (an offer changed or a player unlocked).</summary>
    public void Unlock()
    {
        _locked[0] = false;
        _locked[1] = false;
        _confirmed[0] = false;
        _confirmed[1] = false;
        this.LockedTick = 0;
        if (this.Phase == PlayerTradePhase.Locked)
        {
            this.Phase = PlayerTradePhase.Open;
        }
    }

    /// <summary>Confirms <paramref name="side"/>, when both offers are locked at <paramref name="revision"/> and the countdown ran out.</summary>
    /// <returns><see langword="false"/> when the confirm is refused.</returns>
    public bool TryConfirm(int side, uint revision, ulong now)
    {
        if (revision != this.Revision || this.Phase != PlayerTradePhase.Locked || now < this.ConfirmOpensAt)
        {
            return false;
        }

        _confirmed[side] = true;
        return true;
    }

    /// <summary>Ends the trade.</summary>
    /// <returns><see langword="false"/> when it was already closed.</returns>
    public bool TryClose()
    {
        if (this.Phase == PlayerTradePhase.Closed)
        {
            return false;
        }

        this.Phase = PlayerTradePhase.Closed;
        return true;
    }
}
