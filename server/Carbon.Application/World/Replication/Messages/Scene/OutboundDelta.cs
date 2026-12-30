// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Application.World.Replication.Messages.Scene;

internal readonly record struct OutboundDelta(
    ulong ConnectionId,
    ulong ServerTick,
    uint LastClientTick,
    float SelfX,
    float SelfY,
    int Offset,
    int Count);
