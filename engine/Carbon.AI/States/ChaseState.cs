// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Steering;
using Carbon.AI.Systems;
using Carbon.Simulation.ECS;

namespace Carbon.AI.States;

/// <summary><see cref="AiState.Chase"/>: closes on the target until it is in reach, or gives up.</summary>
internal sealed class ChaseState : IAiState
{
    private const int UnstuckTicks = 35;
    private const int GiveUpStuckTicks = 160;

    private readonly AiTargetSelector _targets;
    private readonly AiSight _sight;
    private readonly ChaseSteering _steering;
    private readonly AiLocomotion _locomotion;
    private readonly FleeOnset _flee;

    public ChaseState(AiTargetSelector targets, AiSight sight, ChaseSteering steering, AiLocomotion locomotion, FleeOnset flee)
    {
        _targets = targets;
        _sight = sight;
        _steering = steering;
        _locomotion = locomotion;
        _flee = flee;
    }

    public void Step(in AiStepContext context, ref AiBrainComponent brain)
    {
        EntityRegistry entities = context.Entities;
        Entity selected = _targets.SelectThreatTarget(in context, brain.TargetEntity);
        if (selected.IsValid && selected != brain.TargetEntity)
        {
            brain = brain.Targeting(selected);
        }

        Vector2 position = context.Position;
        if (!AiTargetSelector.IsValidLivingTarget(entities, brain.TargetEntity) ||
            Vector2.DistanceSquared(position, brain.HomePosition) > context.LeashRadiusSquared ||
            (context.Tactics.GiveUpTicks > 0 && brain.ChaseTicks >= context.Tactics.GiveUpTicks))
        {
            Retreat.Begin(in context, ref brain);
            return;
        }

        if (_flee.TryBegin(in context, ref brain))
        {
            return;
        }

        Vector2 targetPosition = entities.GetTransform(brain.TargetEntity).Position;
        float distanceSquared = Vector2.DistanceSquared(targetPosition, position);
        bool hasClearance = _sight.HasNavigationClearance(context.World, in context.Terrain, position, targetPosition, context.EntityRadius);
        bool canEngage = hasClearance ||
            (context.Terrain.IsWaterBound && _sight.HasLineOfSight(context.World, in context.Terrain, position, targetPosition));
        if (canEngage && distanceSquared <= brain.AttackRange * brain.AttackRange)
        {
            AiLocomotion.Stop(context.World, context.Entity);
            PathFollower.Drop(in context);
            brain = brain.Striking();
            return;
        }

        this.Close(in context, targetPosition, hasClearance, ref brain);
    }

    private void Close(in AiStepContext context, Vector2 targetPosition, bool hasClearance, ref AiBrainComponent brain)
    {
        Vector2 position = context.Position;
        brain = brain with { ChaseTicks = brain.ChaseTicks + 1 };
        StuckProgress.Track(position, context.Entity, context.TickIndex, ref brain);
        if (brain.StuckTicks >= GiveUpStuckTicks)
        {
            Retreat.Begin(in context, ref brain);
            return;
        }

        // Stuck on the path it has: search again now and then, not on every tick.
        if (brain.StuckTicks > 0 && brain.StuckTicks % UnstuckTicks == 0)
        {
            brain = brain with { RepathCooldownTicks = 0 };
        }

        float ground = AiLocomotion.GroundSpeed(in context);
        Vector2 direction = _steering.Direction(in context, targetPosition, hasClearance, ref brain);
        if (brain.StuckTicks >= UnstuckTicks && direction != Vector2.Zero)
        {
            SteeredBody body = SteeredBody.Of(context.Entities, context.Entity, position);
            if (OpenDirection.TryFind(context.World, in body, direction, OpenDirection.ProbeDistance, brain.UnstuckStrafeSign, out Vector2 open))
            {
                direction = open;
            }
        }

        _locomotion.Walk(in context, direction * (brain.MoveSpeed * ground * context.StatusSpeedScale));
    }
}
