// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;

namespace Carbon.Application.World.Replication.Messages;

/// <summary>A trader's stock pushed to one player (ADR-025).</summary>
internal readonly record struct OutboundTraderStock(ulong ConnectionId, TraderStockSnapshot Stock);
