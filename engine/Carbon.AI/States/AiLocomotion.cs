// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.AI.Systems;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.AI.States;

/// <summary>How an actor moves its body: how fast the ground lets it, standing still and walking.</summary>
internal sealed class AiLocomotion
{
    private readonly AiNavigationSteerer _steerer;

    public AiLocomotion(AiNavigationSteerer steerer) => _steerer = steerer;

    /// <summary>Gets what the ground under the actor does to its speed (1 = nothing).</summary>
    public static float GroundSpeed(in AiStepContext context) =>
        context.Physics is not null ? context.Physics.GetMoveSpeedMultiplier(context.Position, context.Terrain.Mask) : 1f;

    public static void Stop(WorldSimulation world, Entity entity) => SetVelocity(world, entity, Vector2.Zero);

    /// <summary>Walks at <paramref name="velocity"/>, taking a single cliff that lies ahead in a jump.</summary>
    public void Walk(in AiStepContext context, Vector2 velocity)
    {
        _steerer.TryJumpAcrossCliff(context.World, context.Entity, context.Position, context.EntityRadius, in context.Terrain, velocity);
        SetVelocity(context.World, context.Entity, velocity);
    }

    private static void SetVelocity(WorldSimulation world, Entity entity, Vector2 linear)
    {
        if (!world.Entities.HasVelocity(entity))
        {
            return;
        }

        ref Velocity2D velocity = ref world.Entities.GetVelocity(entity);
        if (velocity.Linear != linear)
        {
            velocity.Linear = linear;
            world.MarkDirty(entity, EntityDirtyMask.Velocity);
        }
    }
}
