// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Application.World.Replication.Messages;

/// <summary>A queued <c>ChestChangedEvent</c> for one watching player (ADR-072).</summary>
internal readonly record struct OutboundChestStatus(ulong ConnectionId, ChestStatusSnapshot Status);
