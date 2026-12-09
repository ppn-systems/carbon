// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items;
using Carbon.Abstractions.World.Commerce;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>
/// One player-to-player trade (ADR-059): the two players, the phase, both offers and the lock and confirm flags. Side 0
/// is the requester, side 1 the invited player. Offers name bag slots and hold a copy of the offered item; nothing moves
/// until both players confirm. Owns the phase rules: Requested → Open on accept, Open → Locked once both sides lock the
/// current revision, Confirm only after the countdown, and any offer change or unlock drops back to Open with a new
/// revision. Only touched under the world lock.
/// </summary>
internal sealed class ActivePlayerTrade(uint id, ulong requester, ulong target, ulong startTick, ulong confirmDelayTicks)
{
    private readonly ulong[] _connections = [requester, target];
    private readonly bool[] _locked = new bool[2];
    private readonly bool[] _confirmed = new bool[2];

    /// <summary>Gets the trade id sent to the clients.</summary>
    public uint Id { get; } = id;

    /// <summary>Gets where the trade stands.</summary>
    public PlayerTradePhase Phase { get; private set; } = PlayerTradePhase.Requested;

    /// <summary>Gets the tick the request was sent.</summary>
    public ulong StartTick { get; } = startTick;

    /// <summary>Gets the tick both offers became locked (start of the confirm countdown).</summary>
    public ulong LockedTick { get; private set; }

    /// <summary>Gets the offer revision; raised by every offer change.</summary>
    public uint Revision { get; private set; } = 1;

    /// <summary>Gets the offers, by side. Changed only through <see cref="ReplaceOffer"/>.</summary>
    public PlayerTradeOfferBook[] Offers { get; } = [new(), new()];

    /// <summary>Gets whether the trade is accepted and not yet closed (offers, locks and confirms are taken).</summary>
    public bool IsRunning => this.Phase is PlayerTradePhase.Open or PlayerTradePhase.Locked;

    /// <summary>Gets the first tick Confirm is taken, once both offers are locked.</summary>
    public ulong ConfirmOpensAt => this.LockedTick + confirmDelayTicks;

    /// <summary>Gets the requester's connection.</summary>
    public ulong Requester => _connections[0];

    /// <summary>Gets the invited player's connection.</summary>
    public ulong Target => _connections[1];

    /// <summary>Gets the connection on <paramref name="side"/>.</summary>
    /// <param name="side">0 or 1.</param>
    /// <returns>The connection.</returns>
    public ulong ConnectionOf(int side) => _connections[side];

    /// <summary>Gets the side of <paramref name="connectionId"/>, or -1 when it is not in this trade.</summary>
    /// <param name="connectionId">A connection.</param>
    /// <returns>0, 1 or -1.</returns>
    public int SideOf(ulong connectionId) =>
        connectionId == _connections[0] ? 0 : connectionId == _connections[1] ? 1 : -1;

    /// <summary>Gets whether <paramref name="side"/> locked its offer.</summary>
    public bool IsLocked(int side) => _locked[side];

    /// <summary>Gets whether <paramref name="side"/> confirmed.</summary>
    public bool IsConfirmed(int side) => _confirmed[side];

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
        PlayerTradeOfferBook book = this.Offers[side];
        book.Gold = gold;
        book.Lines.Clear();
        for (int i = 0; i < lines.Length; i++)
        {
            book.Lines.Add(lines[i]);
        }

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

    /// <summary>Gets whether both sides confirmed, so the swap runs.</summary>
    public bool IsConfirmedByBoth => _confirmed[0] && _confirmed[1];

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
