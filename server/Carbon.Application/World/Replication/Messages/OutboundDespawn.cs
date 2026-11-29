// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Application.World.Replication.Messages;

internal readonly record struct OutboundDespawn(ulong ConnectionId, ulong NetworkId);
