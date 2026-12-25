// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Trading;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>
/// One running trade: its id, the two connections and what they agree on. Side 0 is the requester, side 1 the invited
/// player. Only touched under the world lock.
/// </summary>
internal sealed class ActivePlayerTrade(uint id, ulong requester, ulong target, TradeAgreement agreement)
{
    /// <summary>Gets the trade id sent to the clients.</summary>
    public uint Id { get; } = id;

    /// <summary>Gets the phase, offers and button presses.</summary>
    public TradeAgreement Agreement { get; } = agreement;

    /// <summary>Gets the requester's connection.</summary>
    public ulong Requester { get; } = requester;

    /// <summary>Gets the invited player's connection.</summary>
    public ulong Target { get; } = target;

    /// <summary>Gets the connection on <paramref name="side"/> (0 or 1).</summary>
    public ulong ConnectionOf(int side) => side == 0 ? this.Requester : this.Target;

    /// <summary>Gets the side of <paramref name="connectionId"/>, or -1 when it is not in this trade.</summary>
    public int SideOf(ulong connectionId) => connectionId == this.Requester ? 0 : connectionId == this.Target ? 1 : -1;
}
