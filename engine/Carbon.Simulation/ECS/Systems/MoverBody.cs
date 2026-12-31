// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.ECS.Components;

namespace Carbon.Simulation.ECS.Systems;

/// <summary>What a mover collides with the world as. The default has no collider.</summary>
/// <param name="Collider">Entity collider definition.</param>
/// <param name="HasCollider">Whether <paramref name="Collider"/> is active on the entity.</param>
public readonly record struct MoverBody(Collider2D Collider, bool HasCollider);
