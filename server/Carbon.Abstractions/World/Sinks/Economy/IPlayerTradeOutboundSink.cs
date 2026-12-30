// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Commerce.Trading;

namespace Carbon.Abstractions.World.Sinks.Economy;

/// <summary>Sends player-to-player trade requests and trade state (ADR-059).</summary>
public interface IPlayerTradeOutboundSink
{
    /// <summary>Sends a <c>PlayerTradeInvitedEvent</c> to the invited player.</summary>
    /// <param name="connectionId">The invited player's connection.</param>
    /// <param name="invite">The request.</param>
    void SendPlayerTradeInvitedEvent(ulong connectionId, in PlayerTradeInviteSnapshot invite);

    /// <summary>Sends a <c>PlayerTradeChangedEvent</c> to one participant.</summary>
    /// <param name="connectionId">The participant's connection.</param>
    /// <param name="status">The trade as that participant sees it.</param>
    void SendPlayerTradeChangedEvent(ulong connectionId, in PlayerTradeStatusSnapshot status);
}
