// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Commerce;

namespace Carbon.Abstractions.World.Sinks;

/// <summary>Sends player-to-player trade requests and trade state (ADR-059).</summary>
public interface IPlayerTradeOutboundSink
{
    /// <summary>Sends a <c>PlayerTradeInvite</c> to the invited player.</summary>
    /// <param name="connectionId">The invited player's connection.</param>
    /// <param name="invite">The request.</param>
    void SendPlayerTradeInvite(ulong connectionId, in PlayerTradeInviteSnapshot invite);

    /// <summary>Sends a <c>PlayerTradeStatus</c> to one participant.</summary>
    /// <param name="connectionId">The participant's connection.</param>
    /// <param name="status">The trade as that participant sees it.</param>
    void SendPlayerTradeStatus(ulong connectionId, in PlayerTradeStatusSnapshot status);
}
