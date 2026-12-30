// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Player;

namespace Carbon.Application.World.Replication.Messages.Player;

/// <summary>A player's swim state and oxygen pushed to that player (ADR-032).</summary>
internal readonly record struct OutboundOxygenSync(ulong ConnectionId, PlayerOxygenSnapshot Oxygen);
