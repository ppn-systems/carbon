// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.Fishing;

namespace Carbon.Application.World.Replication.Messages.Player;

/// <summary>The start of a contest queued for its angler (ADR-208).</summary>
internal readonly record struct OutboundFishFight(ulong ConnectionId, FishFightSetup Setup);
