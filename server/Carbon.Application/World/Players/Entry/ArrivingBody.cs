// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Players.Entry;

/// <summary>The body just spawned for a session that is entering.</summary>
/// <param name="ConnectionId">Transport connection of the session.</param>
/// <param name="NetworkId">Network id of the body.</param>
/// <param name="Entity">The body.</param>
internal readonly record struct ArrivingBody(ulong ConnectionId, ulong NetworkId, Entity Entity);
