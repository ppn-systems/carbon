// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Application.World.Replication.Messages;

internal readonly record struct OutboundGuildWarStatus(ulong ConnectionId, GuildWarStatusSnapshot Status);
