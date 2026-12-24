// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Simulation.ECS.Components;

/// <summary>
/// Tag of an entity that is at rest: it does not think, move or collide until the tag is removed. The server gives it to
/// an actor standing on ground that is not loaded, where a step would have to generate terrain for nobody to see.
/// </summary>
public readonly record struct Dormant;
