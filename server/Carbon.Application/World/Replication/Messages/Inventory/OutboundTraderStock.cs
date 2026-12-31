// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Traders;

namespace Carbon.Application.World.Replication.Messages.Inventory;

/// <summary>A trader's stock pushed to one player (ADR-025), backed by <see cref="OutboundBatch"/> column buffers.</summary>
internal readonly record struct OutboundTraderStock(
    ulong ConnectionId,
    ulong TraderNetworkId,
    TraderKind Kind,
    long Epoch,
    int SecondsUntilRestock,
    int OfferOffset,
    int OfferCount,
    int SellOffset,
    int SellCount,
    bool CanRepair,
    byte Currency = 1);
