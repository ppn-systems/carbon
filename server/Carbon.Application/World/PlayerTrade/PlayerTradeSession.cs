// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>
/// One player-to-player trade (ADR-059): the two players, the phase, both offers and the lock and confirm flags. Side 0
/// is the requester, side 1 the invited player. Offers name bag slots and hold a copy of the offered item; nothing moves
/// until both players confirm. Only touched under the world lock.
/// </summary>
internal sealed class PlayerTradeSession(uint id, ulong requester, ulong target, ulong startTick)
{
    private readonly ulong[] _connections = [requester, target];

    /// <summary>Gets the trade id sent to the clients.</summary>
    public uint Id { get; } = id;

    /// <summary>Gets or sets where the trade stands.</summary>
    public PlayerTradePhase Phase { get; set; } = PlayerTradePhase.Requested;

    /// <summary>Gets the tick the request was sent.</summary>
    public ulong StartTick { get; } = startTick;

    /// <summary>Gets or sets the tick both offers became locked (start of the confirm countdown).</summary>
    public ulong LockedTick { get; set; }

    /// <summary>Gets or sets the offer revision; raised by every offer change.</summary>
    public uint Revision { get; set; } = 1;

    /// <summary>Gets the offers, by side.</summary>
    public PlayerTradeOfferBook[] Offers { get; } = [new(), new()];

    /// <summary>Gets the lock flags, by side.</summary>
    public bool[] Locked { get; } = new bool[2];

    /// <summary>Gets the confirm flags, by side.</summary>
    public bool[] Confirmed { get; } = new bool[2];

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

    /// <summary>Clears both locks and confirmations (an offer changed or a player unlocked).</summary>
    public void ResetLocks()
    {
        this.Locked[0] = false;
        this.Locked[1] = false;
        this.Confirmed[0] = false;
        this.Confirmed[1] = false;
        this.LockedTick = 0;
        if (this.Phase == PlayerTradePhase.Locked)
        {
            this.Phase = PlayerTradePhase.Open;
        }
    }
}
