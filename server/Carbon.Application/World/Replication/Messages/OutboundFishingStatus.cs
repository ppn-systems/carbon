// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;

namespace Carbon.Application.World.Replication.Messages;

/// <summary>A cast state queued for its owner (ADR-083).</summary>
internal readonly record struct OutboundFishingStatus(ulong ConnectionId, FishingPhase Phase, int TileX, int TileY, uint ItemId);
