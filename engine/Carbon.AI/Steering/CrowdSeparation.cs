// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.AI.Steering;

/// <summary>The push that keeps actors of a crowd from standing in one another.</summary>
internal sealed class CrowdSeparation
{
    private const float Radius = 26f;
    private const float Strength = 0.65f;

    private readonly uint _layerMask;

    public CrowdSeparation(uint layerMask) => _layerMask = layerMask;

    public Vector2 PushOn(WorldSimulation world, Entity self, Vector2 position, Span<Entity> scratch)
    {
        world.Overlaps.Circle(position, Radius, scratch, out int neighborCount, _layerMask);
        Vector2 push = Vector2.Zero;

        for (int i = 0; i < neighborCount; i++)
        {
            Entity other = scratch[i];
            if (other == self ||
                !world.Entities.IsAlive(other) ||
                !world.Entities.HasTransform(other) ||
                !world.Entities.HasComponent<AiBrainComponent>(other))
            {
                continue;
            }

            Vector2 away = position - world.Entities.GetTransform(other).Position;
            float distSq = away.LengthSquared();
            if (distSq > 1e-4f && distSq < Radius * Radius)
            {
                float dist = MathF.Sqrt(distSq);
                float strength = (Radius - dist) / Radius;
                push += away / dist * (strength * Strength);
            }
        }

        return push;
    }
}
