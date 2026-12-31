// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Travel;

namespace Carbon.Desktop.Abstractions.World.Exploration;

/// <summary>The player's own journey being prepared (ADR-187).</summary>
/// <param name="Serial">Changes when a preparation begins.</param>
/// <param name="Preparing">Whether one runs, as far as the server has told.</param>
/// <param name="Kind">How it is made.</param>
/// <param name="Goal">Where it leads.</param>
/// <param name="GoalId">The waystone it leads to, when the goal is one.</param>
/// <param name="Milliseconds">How long it takes.</param>
public readonly record struct JourneyView(
    uint Serial, bool Preparing, JourneyKind Kind, JourneyGoal Goal, ulong GoalId, uint Milliseconds);
