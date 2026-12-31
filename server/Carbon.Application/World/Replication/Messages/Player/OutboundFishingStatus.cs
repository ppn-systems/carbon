// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing;

namespace Carbon.Application.World.Replication.Messages.Player;

/// <summary>A cast state queued for its owner (ADR-083).</summary>
internal readonly record struct OutboundFishingStatus(
    ulong ConnectionId, FishingPhase Phase, int TileX, int TileY, uint ItemId, bool IsPerfect,
    uint Grams, FishSize Size, bool IsRecord, uint BaitId);
