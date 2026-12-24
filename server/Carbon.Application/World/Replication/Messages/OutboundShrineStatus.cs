// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps;

namespace Carbon.Application.World.Replication.Messages;

/// <summary>A prayer update for one player (ADR-126 D13).</summary>
internal readonly record struct OutboundShrineStatus(ulong ConnectionId, ShrinePhase Phase, ushort BlessingId, int Day, int[] TileXs, int[] TileYs);
