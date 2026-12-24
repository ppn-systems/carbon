// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Replication.Messages;

/// <summary>A totals push of the chests in reach of one player (ADR-123).</summary>
internal readonly record struct OutboundNearbyStorage(ulong ConnectionId, ushort[] ItemIds, int[] Totals);
