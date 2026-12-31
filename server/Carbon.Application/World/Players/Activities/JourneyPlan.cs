// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Travel;

namespace Carbon.Application.World.Players.Activities;

/// <summary>A journey by hand that a player asked for (ADR-187).</summary>
/// <param name="Kind">By what it is made.</param>
/// <param name="Goal">Where it leads, for the words the player reads.</param>
/// <param name="GoalId">The destination of a waystone journey; 0 otherwise.</param>
/// <param name="Target">What the portal request named: a world, or a waystone target; empty for a recall by scroll.</param>
/// <param name="Station">The tile of the stone or balloon used; <see langword="null"/> for a scroll.</param>
internal readonly record struct JourneyPlan(JourneyKind Kind, JourneyGoal Goal, ulong GoalId, string Target, (int X, int Y)? Station);
