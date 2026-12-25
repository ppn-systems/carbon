// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Actors;

/// <summary>
/// The body every villager is given: the radius where an archetype names none, the layer it collides on and the ticks in
/// a second of the world it lives in, which its rests are counted in.
/// </summary>
internal readonly record struct VillagerBody(float DefaultRadius, uint Layer, int TickRate);
