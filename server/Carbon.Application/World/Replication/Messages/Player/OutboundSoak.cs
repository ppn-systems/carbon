// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Replication.Messages.Player;

/// <summary>The soak count of one player (ADR-213).</summary>
internal readonly record struct OutboundSoak(ulong ConnectionId, uint Milliseconds);
