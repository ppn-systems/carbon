// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Navigation;
using Carbon.AI.Tactics;
using Carbon.AI.Threat;
using Carbon.Physics.Obstacles;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.AI.Systems;

/// <summary>
/// Deterministic finite-state machine transitions and per-state stepping for <see cref="AiBehaviorSystem"/>.
/// </summary>
internal sealed class AiStateMachine
{
    private const float FleeProbeDistance = 28f;
    private const uint PatrolDefaultWaitTicks = 20;
    private const int UnstuckTicks = 35;

    /// <summary>Share of max health a leashed monster regains per second while walking home.</summary>
    private const float LeashRegenFractionPerSecond = 0.125f;

    private readonly AiTargetSelector _targetSelector;
    private readonly AiNavigationSteerer _steerer;

    public AiStateMachine(AiTargetSelector targetSelector, AiNavigationSteerer steerer)
    {
        _targetSelector = targetSelector;
        _steerer = steerer;
    }

    public void StepEntity(
        WorldSimulation world,
        EntityRegistry entities,
        IWorldPhysics2D? physics,
        EntityAttachmentStore<ThreatTable> threatStore,
        EntityAttachmentStore<PathWaypointBuffer> pathStore,
        Entity aiEntity,
        ref AiBrainComponent brain,
        in AiActorTerrain terrain,
        in AiTacticsComponent tactics,
        ulong tickIndex,
        float deltaTime,
        bool isNight,
        Span<Entity> aggroScratch,
        Span<Entity> neighborScratch,
        ref AiPathBudget budget,
        Func<EntityRegistry, Entity, float>? getMoveSpeedScale = null,
        Action<WorldSimulation, Entity>? onFleeStarted = null,
        float nightAggroBonus = 1f,
        float detectionScale = 1f,
        uint elapsedTicks = 1)
    {
        if (brain.RepathCooldownTicks > 0)
        {
            brain = brain with { RepathCooldownTicks = brain.RepathCooldownTicks - Math.Min(elapsedTicks, brain.RepathCooldownTicks) };
        }

        Vector2 pos = entities.GetTransform(aiEntity).Position;
        float entityRadius = entities.HasCollider(aiEntity) ? entities.GetCollider(aiEntity).Radius : 7f;
        float nightBonus = isNight && nightAggroBonus > 1f ? nightAggroBonus : 1f;
        float aggroMult = (isNight && tactics.NightAggroMultiplier > 0f ? tactics.NightAggroMultiplier : 1f) * nightBonus;
        float leashMult = (isNight && tactics.NightLeashMultiplier > 0f ? tactics.NightLeashMultiplier : 1f) * nightBonus;
        float leashRadius = brain.LeashRadius * leashMult;
        float leashSq = leashRadius * leashRadius;
        float statusSpeedScale = getMoveSpeedScale is not null ? MathF.Max(0f, getMoveSpeedScale(entities, aiEntity)) : 1f;

        AiStepContext context = new()
        {
            World = world,
            Entities = entities,
            Physics = physics,
            Entity = aiEntity,
            Position = pos,
            EntityRadius = entityRadius,
            Terrain = ref terrain,
            Tactics = ref tactics,
            AggroMultiplier = aggroMult,
            DetectionScale = detectionScale,
            LeashRadiusSquared = leashSq,
            StatusSpeedScale = statusSpeedScale,
            TickIndex = tickIndex,
            DeltaTime = deltaTime,
            ElapsedTicks = elapsedTicks,
            AggroScratch = aggroScratch,
            NeighborScratch = neighborScratch,
            Budget = ref budget,
            OnFleeStarted = onFleeStarted,
        };

        switch (brain.State)
        {
            case AiState.Idle:
            case AiState.Patrol:
                this.StepIdleOrPatrol(in context, threatStore, ref brain);
                break;

            case AiState.Chase:
                this.StepChase(in context, threatStore, pathStore, ref brain);
                break;

            case AiState.Attack:
                this.StepAttackState(in context, threatStore, pathStore, ref brain);
                break;

            case AiState.Flee:
                this.StepFlee(in context, threatStore, pathStore, ref brain);
                break;

            case AiState.ReturnHome:
                this.StepReturnHome(in context, threatStore, pathStore, ref brain);
                break;

            default:
                break;
        }
    }

    private void ApplyMoveVelocity(
        WorldSimulation world,
        Entity aiEntity,
        Vector2 pos,
        float entityRadius,
        in AiActorTerrain terrain,
        Vector2 linear)
    {
        _steerer.TryJumpAcrossCliff(world, aiEntity, pos, entityRadius, in terrain, linear);
        SetEntityVelocity(world, aiEntity, linear);
    }

    private static void SetEntityVelocity(WorldSimulation world, Entity entity, Vector2 linear)
    {
        if (!world.Entities.HasVelocity(entity))
        {
            return;
        }

        ref Velocity2D vel = ref world.Entities.GetVelocity(entity);
        if (vel.Linear != linear)
        {
            vel.Linear = linear;
            world.MarkDirty(entity, EntityDirtyMask.Velocity);
        }
    }

    private void StepIdleOrPatrol(in AiStepContext context, EntityAttachmentStore<ThreatTable> threatStore, ref AiBrainComponent brain)
    {
        WorldSimulation world = context.World;
        Entity aiEntity = context.Entity;
        Vector2 pos = context.Position;
        ref readonly AiActorTerrain terrain = ref context.Terrain;
        ref readonly AiTacticsComponent tactics = ref context.Tactics;
        float aggroMult = context.AggroMultiplier;
        ulong tickIndex = context.TickIndex;
        Span<Entity> aggroScratch = context.AggroScratch;
        Entity target = _targetSelector.SelectTarget(world, context.Entities, threatStore, aiEntity, pos, in brain, in tactics, in terrain, aggroMult * context.DetectionScale, tickIndex, aggroScratch);
        if (target.IsValid)
        {
            brain = brain with
            {
                State = AiState.Chase,
                TargetEntity = target,
                RepathCooldownTicks = 0,
                ChaseTicks = 0
            };

            // Social aggro: the pack joins the pull (alerted allies do not re-broadcast).
            _ = AiPack.CallForHelp(world, aiEntity, pos, target, 1f, aggroMult, aggroScratch);
        }
        else if (brain.Marches)
        {
            // Base defence (ADR-096 D2): with nobody to fight, walk on to the guard post at HomePosition. A blocked
            // marcher keeps pushing at whatever is in the way; the server breaks the plot's structures for it.
            // A marcher ignores the speed of the ground on purpose: a battle keeps its time.
            Vector2 toPost = brain.HomePosition - pos;
            float distanceSq = toPost.LengthSquared();
            Vector2 march = distanceSq > 256f ? toPost / MathF.Sqrt(distanceSq) : Vector2.Zero;
            this.ApplyMoveVelocity(world, aiEntity, pos, context.EntityRadius, in terrain, march * (brain.MoveSpeed * context.StatusSpeedScale));
        }
        else if (brain.State == AiState.Patrol && brain.PatrolRadius > 0f && brain.MoveSpeed > 0f)
        {
            this.StepPatrol(in context, ref brain);
        }
        else
        {
            SetEntityVelocity(world, aiEntity, Vector2.Zero);
        }
    }

    private void StepPatrol(in AiStepContext context, ref AiBrainComponent brain)
    {
        WorldSimulation world = context.World;
        Entity aiEntity = context.Entity;
        Vector2 pos = context.Position;
        float entityRadius = context.EntityRadius;
        ref readonly AiActorTerrain terrain = ref context.Terrain;
        if (brain.PatrolWaitTicks > 0)
        {
            SetEntityVelocity(world, aiEntity, Vector2.Zero);
            brain = brain with { PatrolWaitTicks = brain.PatrolWaitTicks - Math.Min(context.ElapsedTicks, brain.PatrolWaitTicks) };
            return;
        }

        float speedMult = (context.Physics is not null ? context.Physics.GetMoveSpeedMultiplier(pos, terrain.Mask) : 1f) * context.StatusSpeedScale;
        float speed = brain.MoveSpeed * 0.6f * speedMult;

        // An actor that thinks every few ticks walks on between them: closer than that step counts as arrived, or it
        // would pass the waypoint and turn back for ever.
        float arrivalRadius = context.ElapsedTicks > 1 ? MathF.Max(AiNavigationSteerer.PatrolArrivalRadius, speed * context.DeltaTime) : AiNavigationSteerer.PatrolArrivalRadius;
        if (_steerer.TryGetPatrolDirection(world, pos, entityRadius, brain.PatrolDestination, arrivalRadius, in terrain, out Vector2 moveDir))
        {
            this.ApplyMoveVelocity(world, aiEntity, pos, entityRadius, in terrain, moveDir * speed);
            return;
        }

        Vector2 chosen = _steerer.SelectPatrolWaypoint(
            world,
            aiEntity,
            pos,
            entityRadius,
            brain.HomePosition,
            brain.PatrolRadius,
            in terrain,
            context.TickIndex);
        SetEntityVelocity(world, aiEntity, Vector2.Zero);
        brain = brain with
        {
            PatrolDestination = chosen,
            PatrolWaitTicks = PatrolDefaultWaitTicks
        };
    }

    private void StepChase(
        in AiStepContext context,
        EntityAttachmentStore<ThreatTable> threatStore,
        EntityAttachmentStore<PathWaypointBuffer> pathStore,
        ref AiBrainComponent brain)
    {
        WorldSimulation world = context.World;
        EntityRegistry entities = context.Entities;
        IWorldPhysics2D? physics = context.Physics;
        Entity aiEntity = context.Entity;
        Vector2 pos = context.Position;
        float entityRadius = context.EntityRadius;
        ref readonly AiActorTerrain terrain = ref context.Terrain;
        ref readonly AiTacticsComponent tactics = ref context.Tactics;
        float aggroMult = context.AggroMultiplier;
        float leashSq = context.LeashRadiusSquared;
        ulong tickIndex = context.TickIndex;
        Entity selected = AiTargetSelector.SelectThreatTarget(entities, threatStore, aiEntity, brain.TargetEntity, in tactics, tickIndex);
        if (selected.IsValid && selected != brain.TargetEntity)
        {
            brain = brain with { TargetEntity = selected, RepathCooldownTicks = 0 };
        }

        if (!AiTargetSelector.IsValidLivingTarget(entities, brain.TargetEntity) ||
            Vector2.DistanceSquared(pos, brain.HomePosition) > leashSq ||
            (tactics.GiveUpTicks > 0 && brain.ChaseTicks >= tactics.GiveUpTicks))
        {
            BeginReturnHome(world, aiEntity, threatStore, pathStore, ref brain);
            return;
        }

        if (TryBeginFlee(world, aiEntity, pos, in tactics, aggroMult, context.AggroScratch, context.OnFleeStarted, ref brain))
        {
            return;
        }

        Vector2 targetPos = entities.GetTransform(brain.TargetEntity).Position;
        Vector2 toTarget = targetPos - pos;
        float distSq = toTarget.LengthSquared();
        bool hasClearance = _steerer.HasNavigationClearance(world, in terrain, pos, targetPos, entityRadius);
        bool canEngage = hasClearance || (terrain.IsWaterBound && _steerer.HasLineOfSight(world, in terrain, pos, targetPos));

        if (canEngage && distSq <= brain.AttackRange * brain.AttackRange)
        {
            SetEntityVelocity(world, aiEntity, Vector2.Zero);
            if (pathStore.TryGet(aiEntity, out PathWaypointBuffer? chasePath))
            {
                chasePath.Clear();
            }

            brain = brain with { State = AiState.Attack, WindupRemainingTicks = 0, ChaseTicks = 0 };
        }
        else
        {
            brain = brain with { ChaseTicks = brain.ChaseTicks + 1 };
            UpdateProgress(pos, ref brain, aiEntity, tickIndex);
            if (brain.StuckTicks >= 160)
            {
                BeginReturnHome(world, aiEntity, threatStore, pathStore, ref brain);
                return;
            }

            // Stuck on the path it has: search again now and then, not on every tick.
            if (brain.StuckTicks > 0 && brain.StuckTicks % UnstuckTicks == 0)
            {
                brain = brain with { RepathCooldownTicks = 0 };
            }

            float speedMult = physics is not null ? physics.GetMoveSpeedMultiplier(pos, terrain.Mask) : 1f;
            Vector2 moveDir = _steerer.ComputeChaseDirection(
                world,
                aiEntity,
                pos,
                targetPos,
                hasClearance,
                in terrain,
                pathStore,
                ref brain,
                in tactics,
                distSq,
                toTarget,
                context.NeighborScratch,
                ref context.Budget);
            if (brain.StuckTicks >= UnstuckTicks && moveDir != Vector2.Zero)
            {
                if (AiSteering.TryFindOpenDirection(world, pos, moveDir, FleeProbeDistance, brain.UnstuckStrafeSign, out Vector2 unstuckDir))
                {
                    moveDir = unstuckDir;
                }
            }

            this.ApplyMoveVelocity(world, aiEntity, pos, entityRadius, in terrain, moveDir * (brain.MoveSpeed * speedMult * context.StatusSpeedScale));
        }
    }

    private void StepAttackState(
        in AiStepContext context,
        EntityAttachmentStore<ThreatTable> threatStore,
        EntityAttachmentStore<PathWaypointBuffer> pathStore,
        ref AiBrainComponent brain)
    {
        WorldSimulation world = context.World;
        Entity aiEntity = context.Entity;
        Vector2 pos = context.Position;
        ref readonly AiTacticsComponent tactics = ref context.Tactics;
        Entity activeThreat = AiTargetSelector.SelectThreatTarget(context.Entities, threatStore, aiEntity, brain.TargetEntity, in tactics, context.TickIndex);
        if (activeThreat.IsValid && activeThreat != brain.TargetEntity)
        {
            brain = brain with
            {
                TargetEntity = activeThreat,
                State = AiState.Chase,
                WindupRemainingTicks = 0,
                RepathCooldownTicks = 0,
                ChaseTicks = 0
            };
            return;
        }

        if (!AiTargetSelector.IsValidLivingTarget(context.Entities, brain.TargetEntity) ||
            Vector2.DistanceSquared(pos, brain.HomePosition) > context.LeashRadiusSquared)
        {
            BeginReturnHome(world, aiEntity, threatStore, pathStore, ref brain);
            return;
        }

        if (TryBeginFlee(world, aiEntity, pos, in tactics, context.AggroMultiplier, context.AggroScratch, context.OnFleeStarted, ref brain))
        {
            return;
        }

        this.StepAttack(world, aiEntity, pos, context.EntityRadius, in context.Terrain, ref brain);
    }

    private void StepFlee(
        in AiStepContext context,
        EntityAttachmentStore<ThreatTable> threatStore,
        EntityAttachmentStore<PathWaypointBuffer> pathStore,
        ref AiBrainComponent brain)
    {
        WorldSimulation world = context.World;
        EntityRegistry entities = context.Entities;
        IWorldPhysics2D? physics = context.Physics;
        Entity aiEntity = context.Entity;
        Vector2 pos = context.Position;
        ref readonly AiActorTerrain terrain = ref context.Terrain;
        float leashSq = context.LeashRadiusSquared;
        if (Vector2.DistanceSquared(pos, brain.HomePosition) > leashSq || !AiTargetSelector.IsValidLivingTarget(entities, brain.TargetEntity))
        {
            BeginReturnHome(world, aiEntity, threatStore, pathStore, ref brain);
            return;
        }

        if (brain.FleeRemainingTicks == 0)
        {
            brain = brain with { State = AiState.Chase, RepathCooldownTicks = 0, ChaseTicks = 0 };
            return;
        }

        Vector2 away = pos - entities.GetTransform(brain.TargetEntity).Position;
        float awayLenSq = away.LengthSquared();
        Vector2 fleeDir = awayLenSq > 1e-6f ? away / MathF.Sqrt(awayLenSq) : Vector2.UnitX;
        float side = (aiEntity.Id & 1) == 0 ? 1f : -1f;
        Vector2 fleeVelocity = Vector2.Zero;
        if (AiSteering.TryFindOpenDirection(world, pos, fleeDir, FleeProbeDistance, side, out Vector2 openDir))
        {
            float fleeSpeedMult = (physics is not null ? physics.GetMoveSpeedMultiplier(pos, terrain.Mask) : 1f) * context.StatusSpeedScale;
            fleeVelocity = openDir * (brain.MoveSpeed * fleeSpeedMult);
        }

        this.ApplyMoveVelocity(world, aiEntity, pos, context.EntityRadius, in terrain, fleeVelocity);
        brain = brain with { FleeRemainingTicks = brain.FleeRemainingTicks - 1 };
    }

    private void StepReturnHome(
        in AiStepContext context,
        EntityAttachmentStore<ThreatTable> threatStore,
        EntityAttachmentStore<PathWaypointBuffer> pathStore,
        ref AiBrainComponent brain)
    {
        WorldSimulation world = context.World;
        EntityRegistry entities = context.Entities;
        IWorldPhysics2D? physics = context.Physics;
        Entity aiEntity = context.Entity;
        Vector2 pos = context.Position;
        float entityRadius = context.EntityRadius;
        ref readonly AiActorTerrain terrain = ref context.Terrain;
        float deltaTime = context.DeltaTime;
        Vector2 toHome = brain.HomePosition - pos;
        float homeDistSq = toHome.LengthSquared();
        if (homeDistSq <= 64f)
        {
            SetEntityVelocity(world, aiEntity, Vector2.Zero);
            ResetAggroAndPath(threatStore, pathStore, aiEntity);

            if (entities.HasHealth(aiEntity))
            {
                ref HealthComponent hp = ref entities.GetHealth(aiEntity);
                if (hp.Current < hp.Max)
                {
                    hp = new HealthComponent(hp.Max, hp.Max);
                    world.MarkDirty(aiEntity, EntityDirtyMask.Health);
                }
            }

            brain = brain with
            {
                State = brain.PatrolRadius > 0f ? AiState.Patrol : AiState.Idle,
                TargetEntity = Entity.Null,
                CooldownRemainingTicks = 0,
                WindupRemainingTicks = 0,
                RepathCooldownTicks = 0,
                ChaseTicks = 0,
                FleeRemainingTicks = 0,
                HasFled = false,
                StuckTicks = 0,
                LastProgressPosition = pos,
                UnstuckStrafeSign = 0
            };
            return;
        }

        if (entities.HasHealth(aiEntity))
        {
            ref HealthComponent hp = ref entities.GetHealth(aiEntity);
            if (hp.Current < hp.Max)
            {
                float healed = MathF.Min(hp.Max, hp.Current + (hp.Max * LeashRegenFractionPerSecond * deltaTime));
                hp = new HealthComponent(healed, hp.Max);
                world.MarkDirty(aiEntity, EntityDirtyMask.Health);
            }
        }

        UpdateProgress(pos, ref brain, aiEntity, 0UL);
        if (brain.StuckTicks >= 120)
        {
            entities.SetTransform(aiEntity, new Transform2D(brain.HomePosition));
            world.MarkDirty(aiEntity, EntityDirtyMask.Transform);
            SetEntityVelocity(world, aiEntity, Vector2.Zero);
            ResetAggroAndPath(threatStore, pathStore, aiEntity);
            if (entities.HasHealth(aiEntity))
            {
                ref HealthComponent hp = ref entities.GetHealth(aiEntity);
                if (hp.Current < hp.Max)
                {
                    hp = new HealthComponent(hp.Max, hp.Max);
                    world.MarkDirty(aiEntity, EntityDirtyMask.Health);
                }
            }

            brain = brain with
            {
                State = brain.PatrolRadius > 0f ? AiState.Patrol : AiState.Idle,
                TargetEntity = Entity.Null,
                CooldownRemainingTicks = 0,
                WindupRemainingTicks = 0,
                RepathCooldownTicks = 0,
                ChaseTicks = 0,
                FleeRemainingTicks = 0,
                HasFled = false,
                StuckTicks = 0,
                LastProgressPosition = brain.HomePosition,
                UnstuckStrafeSign = 0,
            };
            return;
        }

        float speedMult = (physics is not null ? physics.GetMoveSpeedMultiplier(pos, terrain.Mask) : 1f) * context.StatusSpeedScale;
        Vector2 dirHome = _steerer.ComputeReturnDirection(
            world,
            aiEntity,
            entityRadius,
            pos,
            brain.HomePosition,
            in terrain,
            pathStore,
            ref brain,
            homeDistSq,
            toHome,
            ref context.Budget);
        this.ApplyMoveVelocity(world, aiEntity, pos, entityRadius, in terrain, dirHome * (brain.MoveSpeed * speedMult));
    }

    private void StepAttack(
        WorldSimulation world,
        Entity aiEntity,
        Vector2 pos,
        float entityRadius,
        in AiActorTerrain terrain,
        ref AiBrainComponent brain)
    {
        EntityRegistry entities = world.Entities;
        Vector2 atkTargetPos = entities.GetTransform(brain.TargetEntity).Position;
        float disengageRange = brain.AttackRange * 1.18f;
        bool inDisengageRange = Vector2.DistanceSquared(pos, atkTargetPos) <= (disengageRange * disengageRange);
        bool canSeeTarget = _steerer.HasLineOfSight(world, in terrain, pos, atkTargetPos);

        if (brain.WindupRemainingTicks == 0 && (!canSeeTarget || !inDisengageRange))
        {
            brain = brain with { State = AiState.Chase, RepathCooldownTicks = 0 };
            return;
        }

        if (brain.ExternalAttackControl)
        {
            return;
        }

        if (brain.WindupTicks == 0)
        {
            SetEntityVelocity(world, aiEntity, Vector2.Zero);
            if (brain.CooldownRemainingTicks == 0)
            {
                world.PublishEvent(new AiAttackReadyEvent(aiEntity, brain.TargetEntity));
                brain = brain with { CooldownRemainingTicks = brain.AttackCooldownTicks };
            }
            else
            {
                brain = brain with { CooldownRemainingTicks = brain.CooldownRemainingTicks - 1 };
            }
        }
        else if (brain.WindupRemainingTicks > 0)
        {
            uint nextWindup = brain.WindupRemainingTicks - 1;
            if (nextWindup <= 2 && nextWindup > 0 && brain.AttackRange <= 64f)
            {
                Vector2 lungeDelta = atkTargetPos - pos;
                float lungeLenSq = lungeDelta.LengthSquared();
                Vector2 lungeVel = lungeLenSq > 1e-4f
                    ? lungeDelta / MathF.Sqrt(lungeLenSq) * (brain.MoveSpeed * 1.4f)
                    : Vector2.Zero;
                SetEntityVelocity(world, aiEntity, lungeVel);
                brain = brain with { WindupRemainingTicks = nextWindup };
            }
            else if (nextWindup == 0)
            {
                SetEntityVelocity(world, aiEntity, Vector2.Zero);
                if (inDisengageRange && canSeeTarget)
                {
                    world.PublishEvent(new AiAttackReadyEvent(aiEntity, brain.TargetEntity));
                    brain = brain with
                    {
                        WindupRemainingTicks = 0,
                        CooldownRemainingTicks = brain.AttackCooldownTicks
                    };
                }
                else
                {
                    brain = brain with
                    {
                        State = AiState.Chase,
                        WindupRemainingTicks = 0,
                        CooldownRemainingTicks = Math.Max(4U, brain.AttackCooldownTicks / 2U),
                        RepathCooldownTicks = 0
                    };
                }
            }
            else
            {
                SetEntityVelocity(world, aiEntity, Vector2.Zero);
                brain = brain with { WindupRemainingTicks = nextWindup };
            }
        }
        else if (brain.CooldownRemainingTicks == 0)
        {
            SetEntityVelocity(world, aiEntity, Vector2.Zero);
            brain = brain with { WindupRemainingTicks = brain.WindupTicks };
        }
        else
        {
            Vector2 cooldownVel = Vector2.Zero;
            if (brain.AttackRange > 64f)
            {
                Vector2 away = pos - atkTargetPos;
                float awayLenSq = away.LengthSquared();
                float kiteThreshold = brain.AttackRange * 0.38f;
                if (awayLenSq > 1e-4f && awayLenSq < (kiteThreshold * kiteThreshold))
                {
                    Vector2 retreatDir = away / MathF.Sqrt(awayLenSq);
                    if (_steerer.HasNavigationClearance(world, in terrain, pos, pos + (retreatDir * 24f), entityRadius))
                    {
                        cooldownVel = retreatDir * (brain.MoveSpeed * 0.65f);
                    }
                }
            }

            SetEntityVelocity(world, aiEntity, cooldownVel);
            brain = brain with { CooldownRemainingTicks = brain.CooldownRemainingTicks - 1 };
        }
    }

    private static void BeginReturnHome(
        WorldSimulation world,
        Entity aiEntity,
        EntityAttachmentStore<ThreatTable> threatStore,
        EntityAttachmentStore<PathWaypointBuffer> pathStore,
        ref AiBrainComponent brain)
    {
        ResetAggroAndPath(threatStore, pathStore, aiEntity);
        if (brain.State != AiState.Chase)
        {
            SetEntityVelocity(world, aiEntity, Vector2.Zero);
        }

        brain = brain with
        {
            // A marcher goes back to marching instead: walking home heals and, when stuck, teleports.
            State = brain.Marches ? AiState.Idle : AiState.ReturnHome,
            // What stuck the chase says nothing about the way home: kept, the first step home would already count as
            // stuck there and teleport the monster home at full health.
            StuckTicks = 0,
            LastProgressPosition = default,
            UnstuckStrafeSign = 0,
            TargetEntity = Entity.Null,
            WindupRemainingTicks = 0,
            RepathCooldownTicks = 0,
            ChaseTicks = 0,
            FleeRemainingTicks = 0
        };
    }

    private static bool TryBeginFlee(
        WorldSimulation world,
        Entity aiEntity,
        Vector2 pos,
        in AiTacticsComponent tactics,
        float assistMult,
        Span<Entity> scratch,
        Action<WorldSimulation, Entity>? onFleeStarted,
        ref AiBrainComponent brain)
    {
        if (brain.HasFled || tactics.FleeHealthFraction <= 0f || tactics.FleeTicks == 0 || !world.Entities.HasHealth(aiEntity))
        {
            return false;
        }

        HealthComponent hp = world.Entities.GetHealth(aiEntity);
        if (hp.IsDead || hp.Max <= 0f || hp.Current > hp.Max * tactics.FleeHealthFraction)
        {
            return false;
        }

        brain = brain with
        {
            State = AiState.Flee,
            FleeRemainingTicks = tactics.FleeTicks,
            HasFled = true,
            WindupRemainingTicks = 0,
            ChaseTicks = 0
        };

        // A wounded pack member screams for help; allies weigh its attacker heavily.
        _ = AiPack.CallForHelp(world, aiEntity, pos, brain.TargetEntity, hp.Max * 0.5f, assistMult, scratch);
        onFleeStarted?.Invoke(world, aiEntity);
        return true;
    }

    private static void ResetAggroAndPath(
        EntityAttachmentStore<ThreatTable> threatStore,
        EntityAttachmentStore<PathWaypointBuffer> pathStore,
        Entity aiEntity)
    {
        if (threatStore.TryGet(aiEntity, out ThreatTable? threats))
        {
            threats.Clear();
        }

        if (pathStore.TryGet(aiEntity, out PathWaypointBuffer? path))
        {
            path.Clear();
        }
    }

    private static void UpdateProgress(Vector2 pos, ref AiBrainComponent brain, Entity aiEntity, ulong tickIndex)
    {
        if (brain.LastProgressPosition == default && brain.StuckTicks == 0)
        {
            brain = brain with { LastProgressPosition = pos };
            return;
        }

        if (Vector2.DistanceSquared(pos, brain.LastProgressPosition) < 9f)
        {
            sbyte sign = brain.UnstuckStrafeSign;
            if (sign == 0)
            {
                sign = (((aiEntity.Id + (int)(tickIndex / 40UL)) & 1) == 0) ? (sbyte)1 : (sbyte)-1;
            }
            else if (brain.StuckTicks > 0 && (brain.StuckTicks % 40) == 0)
            {
                sign = (sbyte)-sign;
            }

            brain = brain with
            {
                StuckTicks = (ushort)Math.Min(ushort.MaxValue, brain.StuckTicks + 1),
                UnstuckStrafeSign = sign,
            };
            return;
        }

        brain = brain with
        {
            LastProgressPosition = pos,
            StuckTicks = 0,
            UnstuckStrafeSign = 0,
        };
    }
}
