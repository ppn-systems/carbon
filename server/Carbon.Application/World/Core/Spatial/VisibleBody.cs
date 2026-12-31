// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Core.Spatial;

/// <summary>A body that was in an observer's view before and still is.</summary>
/// <param name="Entity">The body.</param>
/// <param name="NetworkId">Its network id.</param>
public readonly record struct VisibleBody(Entity Entity, ulong NetworkId);
