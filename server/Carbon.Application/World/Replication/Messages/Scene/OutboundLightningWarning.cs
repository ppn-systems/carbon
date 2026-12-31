// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Replication.Messages.Scene;

/// <summary>A lightning warning queued for one player who can see the spot (ADR-091).</summary>
internal readonly record struct OutboundLightningWarning(ulong ConnectionId, float X, float Y, ulong StrikeTick);
