// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Commerce.Trading;

namespace Carbon.Application.World.Replication.Messages.Inventory;

/// <summary>A queued <c>PlayerTradeChangedEvent</c> for one participant (ADR-059).</summary>
/// <param name="ConnectionId">The participant's connection.</param>
/// <param name="Status">The trade as that participant sees it.</param>
internal readonly record struct OutboundPlayerTradeStatus(ulong ConnectionId, PlayerTradeStatusSnapshot Status);
