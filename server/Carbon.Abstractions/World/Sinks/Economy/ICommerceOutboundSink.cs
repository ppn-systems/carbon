// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Contracts.Items.Forge;

namespace Carbon.Abstractions.World.Sinks.Economy;

/// <summary>
/// Outbound sink for wallet balances, trader stock syncs, and world-wide forge enhancement announcements.
/// </summary>
public interface ICommerceOutboundSink
{
    /// <summary>Pushes the owning player's server-authoritative gold and diamond balances (ADR-012).</summary>
    void SendWalletChangedEvent(ulong connectionId, long gold, long diamonds, ulong sequence);

    /// <summary>Pushes a trader's stock to the player trading with it (ADR-025).</summary>
    void SendOpenTraderReply(ulong connectionId, in TraderStockSnapshot stock);

    /// <summary>
    /// Sends a world-wide forge announcement (ADR-024): a high-level success or a destroyed item.
    /// </summary>
    void SendEnhancementAnnouncedEvent(
        ReadOnlySpan<ulong> recipientConnectionIds,
        string playerName,
        ushort itemId,
        EnhancementOutcome outcome,
        byte level);
}
