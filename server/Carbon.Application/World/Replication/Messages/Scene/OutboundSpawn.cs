// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Entities;

namespace Carbon.Application.World.Replication.Messages.Scene;

internal readonly record struct OutboundSpawn(ulong ConnectionId, EntitySpawnSnapshot Snapshot);
