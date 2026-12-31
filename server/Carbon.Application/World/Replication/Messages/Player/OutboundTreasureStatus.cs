// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Treasure;

namespace Carbon.Application.World.Replication.Messages.Player;

/// <summary>A treasure hunt state queued for its owner (ADR-088).</summary>
internal readonly record struct OutboundTreasureStatus(
    ulong ConnectionId, TreasureEvent Event, byte Tier, int CentreX, int CentreY, ushort RadiusTiles);
