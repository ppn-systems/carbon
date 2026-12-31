// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Combat;

namespace Carbon.Application.World.Replication.Messages.Combat;

/// <summary>A queued <c>DuelChangedEvent</c> for one player (ADR-084).</summary>
internal readonly record struct OutboundDuelStatus(ulong ConnectionId, DuelStatusSnapshot Status);
