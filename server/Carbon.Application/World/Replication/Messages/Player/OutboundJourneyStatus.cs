// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Travel;

namespace Carbon.Application.World.Replication.Messages.Player;

/// <summary>What one traveller is told of their journey (ADR-187 D6).</summary>
internal readonly record struct OutboundJourneyStatus(
    ulong ConnectionId,
    JourneyPhase Phase,
    JourneyKind Kind,
    JourneyStop Stop,
    JourneyGoal Goal,
    ulong GoalId,
    uint Milliseconds);
