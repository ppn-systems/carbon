// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Actors;

/// <summary>The body every villager is given: the radius where an archetype names none, and the layer it collides on.</summary>
internal readonly record struct VillagerBody(float DefaultRadius, uint Layer);
