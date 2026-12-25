// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Steering;
using Carbon.AI.Systems;
using Carbon.AI.Threat;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;

namespace Carbon.AI.States;

/// <summary>
/// <see cref="AiState.ReturnHome"/>: walks home, healing on the way, and is whole when it arrives. One that cannot get
/// there is moved.
/// </summary>
internal sealed class ReturnHomeState : IAiState
{
    private const float ArrivalRadiusSquared = 64f;
    private const int MoveHomeStuckTicks = 120;

    /// <summary>Share of max health a leashed monster regains per second while walking home.</summary>
    private const float RegenFractionPerSecond = 0.125f;

    private const uint RepathIntervalTicks = 15;

    private readonly AiSight _sight;
    private readonly PathFollower _paths;
    private readonly AiLocomotion _locomotion;

    public ReturnHomeState(AiSight sight, PathFollower paths, AiLocomotion locomotion)
    {
        _sight = sight;
        _paths = paths;
        _locomotion = locomotion;
    }

    public void Step(in AiStepContext context, ref AiBrainComponent brain)
    {
        Vector2 position = context.Position;
        Vector2 toHome = brain.HomePosition - position;
        float distanceSquared = toHome.LengthSquared();
        if (distanceSquared <= ArrivalRadiusSquared)
        {
            Arrive(in context, position, ref brain);
            return;
        }

        Heal(in context, context.DeltaTime);
        StuckProgress.Track(position, context.Entity, 0UL, ref brain);
        if (brain.StuckTicks >= MoveHomeStuckTicks)
        {
            context.Entities.SetTransform(context.Entity, new Transform2D(brain.HomePosition));
            context.World.MarkDirty(context.Entity, EntityDirtyMask.Transform);
            Arrive(in context, brain.HomePosition, ref brain);
            return;
        }

        float ground = AiLocomotion.GroundSpeed(in context) * context.StatusSpeedScale;
        Vector2 direction = this.WayHome(in context, toHome, distanceSquared, ref brain);
        _locomotion.Walk(in context, direction * (brain.MoveSpeed * ground));
    }

    // Along a path while something stands between, else straight.
    private Vector2 WayHome(in AiStepContext context, Vector2 toHome, float distanceSquared, ref AiBrainComponent brain)
    {
        Vector2 home = brain.HomePosition;
        if (!_sight.HasNavigationClearance(context.World, in context.Terrain, context.Position, home, context.EntityRadius) &&
            context.Terrain.EntityGrid is not null)
        {
            if (_paths.TryFollow(in context, home, RepathIntervalTicks, ref brain, out Vector2 along))
            {
                return along;
            }
        }
        else
        {
            PathFollower.Drop(in context);
        }

        return distanceSquared > 1e-6f ? toHome / MathF.Sqrt(distanceSquared) : Vector2.Zero;
    }

    private static void Arrive(in AiStepContext context, Vector2 position, ref AiBrainComponent brain)
    {
        AiLocomotion.Stop(context.World, context.Entity);
        EnemyLoss.ForgetAll(context.Entities, context.Entity);
        Heal(in context, float.PositiveInfinity);
        brain = brain.AtHome(position);
    }

    // Regains what so many seconds of walking give; infinitely many give everything.
    private static void Heal(in AiStepContext context, float seconds)
    {
        if (!context.Entities.HasHealth(context.Entity))
        {
            return;
        }

        ref HealthComponent health = ref context.Entities.GetHealth(context.Entity);
        if (health.Current < health.Max)
        {
            health = new HealthComponent(MathF.Min(health.Max, health.Current + (health.Max * RegenFractionPerSecond * seconds)), health.Max);
            context.World.MarkDirty(context.Entity, EntityDirtyMask.Health);
        }
    }
}
