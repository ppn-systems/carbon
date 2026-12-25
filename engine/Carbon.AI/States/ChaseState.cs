// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Navigation;
using Carbon.AI.Systems;
using Carbon.AI.Tactics;
using Carbon.Simulation.ECS;

namespace Carbon.AI.States;

/// <summary><see cref="AiState.Chase"/>: closes on the target until it is in reach, or gives up.</summary>
internal sealed class ChaseState : IAiState
{
    private const int UnstuckTicks = 35;
    private const int GiveUpStuckTicks = 160;

    private readonly AiTargetSelector _targets;
    private readonly AiNavigationSteerer _steerer;
    private readonly AiLocomotion _locomotion;
    private readonly FleeOnset _flee;

    public ChaseState(AiTargetSelector targets, AiNavigationSteerer steerer, AiLocomotion locomotion, FleeOnset flee)
    {
        _targets = targets;
        _steerer = steerer;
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
        bool hasClearance = _steerer.HasNavigationClearance(context.World, in context.Terrain, position, targetPosition, context.EntityRadius);
        bool canEngage = hasClearance ||
            (context.Terrain.IsWaterBound && _steerer.HasLineOfSight(context.World, in context.Terrain, position, targetPosition));
        if (canEngage && distanceSquared <= brain.AttackRange * brain.AttackRange)
        {
            AiLocomotion.Stop(context.World, context.Entity);
            if (entities.GetAttachmentStore<PathWaypointBuffer>().TryGet(context.Entity, out PathWaypointBuffer? path))
            {
                path.Clear();
            }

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
        Vector2 toTarget = targetPosition - position;
        Vector2 direction = _steerer.ComputeChaseDirection(
            context.World,
            context.Entity,
            position,
            targetPosition,
            hasClearance,
            in context.Terrain,
            context.Entities.GetAttachmentStore<PathWaypointBuffer>(),
            ref brain,
            in context.Tactics,
            toTarget.LengthSquared(),
            toTarget,
            context.NeighborScratch,
            ref context.Budget);
        if (brain.StuckTicks >= UnstuckTicks && direction != Vector2.Zero &&
            AiSteering.TryFindOpenDirection(context.World, position, direction, AiSteering.ProbeDistance, brain.UnstuckStrafeSign, out Vector2 open))
        {
            direction = open;
        }

        _locomotion.Walk(in context, direction * (brain.MoveSpeed * ground * context.StatusSpeedScale));
    }
}
