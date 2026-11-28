// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;

namespace Carbon.Application.World.Replication.Messages;

internal readonly record struct OutboundStatsSync(
    ulong ConnectionId,
    PlayerStatsSnapshot Snapshot,
    int CooldownOffset,
    int CooldownCount);
