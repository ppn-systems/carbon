// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Storage;

namespace Carbon.Application.World.Replication.Messages.Inventory;

/// <summary>A totals push of the chests in reach of one player (ADR-123).</summary>
internal readonly record struct OutboundNearbyStorage(ulong ConnectionId, NearbyItemWire[] Items);
