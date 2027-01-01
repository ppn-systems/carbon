// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Environment;

namespace Carbon.Application.World.Replication.Messages.Player;

/// <summary>A cast state queued for its owner (ADR-083).</summary>
internal readonly record struct OutboundFishingStatus(ulong ConnectionId, FishingStatusSnapshot Status);
