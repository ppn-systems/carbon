// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Player;

namespace Carbon.Application.World.Replication.Messages.Combat;

/// <summary>A player's death pushed to that player (ADR-031).</summary>
internal readonly record struct OutboundPlayerDeath(ulong ConnectionId, PlayerDeathSnapshot Death);
