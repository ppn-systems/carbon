// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Systems;
using Carbon.AI.Tactics;
using Carbon.Combat.Attacks;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Shapes;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS.Systems;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Creatures.Systems;

/// <summary>
/// Combat decision layer for monsters on top of <see cref="AiBehaviorSystem"/>. While the brain is in
/// <see cref="AiState.Attack"/> it picks the first ready attack profile whose range window contains the target,
/// otherwise positions the monster by <see cref="MonsterBehaviorDefinition.Role"/>: ranged monsters and casters back
/// off below <see cref="MonsterDefinition.RetreatRange"/> (sliding along walls), hold their preferred range and strafe
/// between shots; melee monsters close in to distinct surround slots. Attacks are interrupted when the brain leashes
/// home, flees, or loses its target.
/// Executes in <see cref="SimulationPhase.PreUpdate"/>; register after <see cref="AiBehaviorSystem"/> and before
/// <see cref="AttackSystem"/>. Zero-allocation per tick.
/// </summary>
public sealed class MonsterBrainSystem : ISimulationSystem
{
    private const float RetreatSpeedFactor = 0.8f;
    private const float RetreatProbeDistance = 24f;
    private const float ApproachSpeedFactor = 0.6f;
    private const float SlotHoldSpeedFactor = 0.5f;
    private const float SlotArrivalDistance = 4f;
    private const int MaxSlotNeighbors = 16;
    private const float CrowdRadiusFactor = 2.2f;

    private readonly MonsterCatalog _catalog;
    private readonly AttackSystem _attacks;

    /// <summary>
    /// Initializes a new instance of the <see cref="MonsterBrainSystem"/> class.
    /// </summary>
    /// <param name="catalog">Monster catalog.</param>
    /// <param name="attacks">Attack system built from <see cref="MonsterCatalog.AttackProfiles"/>.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="attacks"/> was not built from the catalog profiles.</exception>
    public MonsterBrainSystem(MonsterCatalog catalog, AttackSystem attacks)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(attacks);

        if (attacks.ProfileCount != catalog.AttackProfiles.Length)
        {
            throw new ArgumentException("Attack system profiles must be built from the monster catalog.", nameof(attacks));
        }

        _catalog = catalog;
        _attacks = attacks;
    }

    /// <inheritdoc/>
    public SimulationPhase Phase => SimulationPhase.PreUpdate;

    /// <inheritdoc/>
    public void Update(WorldSimulation world, FixedTickArgs tick)
    {
        ArgumentNullException.ThrowIfNull(world);

        EntityRegistry entities = world.Entities;
        ComponentPool<MonsterComponent> pool = entities.GetPool<MonsterComponent>();
        ReadOnlySpan<int> slots = pool.EntitySlots;
        ReadOnlySpan<MonsterComponent> monsters = pool.AsSpan();
        IWorldPhysics2D? physics = world.WorldPhysics ?? world.ObstacleGrid;
        Span<Entity> slotScratch = stackalloc Entity[MaxSlotNeighbors];
        EntityAttachmentStore<StatusEffectBuffer> statusStore = entities.GetAttachmentStore<StatusEffectBuffer>();

        for (int i = 0; i < slots.Length; i++)
        {
            Entity entity = entities.GetEntity(slots[i]);
            if (!entity.IsValid ||
                !entities.HasTransform(entity) ||
                !entities.HasComponent<AiBrainComponent>(entity) ||
                !entities.TryGetComponent(entity, out AttackStateComponent attack))
            {
                continue;
            }

            AiBrainComponent brain = entities.GetComponent<AiBrainComponent>(entity);
            bool hasHealth = entities.HasHealth(entity);
            HealthComponent hp = hasHealth ? entities.GetHealth(entity) : default;
            bool dead = hasHealth && hp.IsDead;
            float hpFraction = hasHealth && hp.Max > 0f ? hp.Current / hp.Max : 1f;
            float statusSpeedScale = 1f;
            float statusDamageScale = 1f;
            bool stunned = false;
            if (statusStore.TryGet(entity, out StatusEffectBuffer? statusBuf) && statusBuf is not null)
            {
                stunned = (statusBuf.ActiveControlMask & CrowdControlMask.Stunned) != 0;
                statusSpeedScale = statusBuf.MoveSpeedScale;
                statusDamageScale = statusBuf.DamageDealtMultiplier;
            }

            if (stunned)
            {
                if (attack.IsBusy)
                {
                    _ = _attacks.Cancel(world, entity);
                }

                SetVelocity(world, entity, Vector2.Zero);
                continue;
            }

            if (attack.IsBusy)
            {
                if (dead || brain.State is AiState.ReturnHome or AiState.Idle or AiState.Patrol or AiState.Flee)
                {
                    _ = _attacks.Cancel(world, entity);
                }

                continue;
            }

            if (dead || brain.State != AiState.Attack || !IsTargetable(entities, brain.TargetEntity))
            {
                continue;
            }

            MonsterComponent monster = monsters[i];
            MonsterDefinition def = _catalog.GetDefinition(monster.MonsterIndex);
            Vector2 pos = entities.GetTransform(entity).Position;
            Vector2 targetPos = entities.GetTransform(brain.TargetEntity).Position;
            Vector2 toTarget = targetPos - pos;
            float dist = toTarget.Length();

            uint terrainMask = entities.HasCollider(entity) ? entities.GetCollider(entity).Mask : uint.MaxValue;
            bool enraged = def.IsBoss && hpFraction <= BossEnrage.HealthFraction;
            float speedMult = (physics is not null ? physics.GetMoveSpeedMultiplier(pos, terrainMask) : 1f) * statusSpeedScale * (enraged ? def.Enrage.SpeedMultiplier : 1f);
            float damageMult = (enraged ? def.Enrage.DamageMultiplier : 1f) * statusDamageScale;
            float speed = brain.MoveSpeed * speedMult;
            Vector2 dir = dist > 1e-3f ? toTarget / dist : Vector2.Zero;
            MonsterBehaviorDefinition behavior = def.Behavior;
            float side = StrafeSign(entity, tick.TickIndex, behavior.StrafeSwitchTicks);
            bool retreatProbed = false;
            bool canRetreat = false;
            Vector2 retreatVelocity = Vector2.Zero;

            // Kiters (ranged / casters) restore their spacing first, sliding along walls; they only use close-range
            // fallbacks when cornered.
            if (dist < def.RetreatRange)
            {
                canRetreat = EnsureRetreatResolved(world, pos, dir, side, speed, ref retreatProbed, ref canRetreat, ref retreatVelocity);
                if (canRetreat)
                {
                    SetVelocity(world, entity, retreatVelocity);
                    continue;
                }
            }

            // Kiters only shoot from inside their preferred band unless cornered, so each shot does not cost ground.
            bool kiter = behavior.Role != MonsterRole.Melee;
            float bandMin = kiter ? _catalog.GetPreferredRange(monster.MonsterIndex) - behavior.RangeTolerance : 0f;
            bool holdFire = kiter && dist < bandMin &&
                EnsureRetreatResolved(world, pos, dir, side, speed, ref retreatProbed, ref canRetreat, ref retreatVelocity);

            // Crowded melee monsters spread around a closer/lower-id ally unless trapped by terrain/walls.
            bool surround = behavior.Role == MonsterRole.Melee && behavior.SurroundRadius > 0f;
            float distSq = dist * dist;
            if (surround && IsCrowded(world, entity, pos, in brain, targetPos, distSq, slotScratch))
            {
                Vector2 slotVelocity = SteerToSlot(world, physics, terrainMask, entity, pos, in brain, targetPos, behavior.SurroundRadius, speed, slotScratch, Vector2.Zero);
                if (slotVelocity != Vector2.Zero)
                {
                    SetVelocity(world, entity, slotVelocity);
                    continue;
                }
            }

            _catalog.GetAttackProfileRange(monster.MonsterIndex, out ushort firstProfile, out int profileCount);
            bool needCloser = false;
            bool needFarther = holdFire;
            bool hasBestProfile = false;
            ushort bestProfileId = 0;
            float bestScore = float.NegativeInfinity;
            if (!holdFire)
            {
                for (int p = 0; p < profileCount; p++)
                {
                    ushort profileId = (ushort)(firstProfile + p);
                    ref readonly AttackProfile profile = ref _attacks.GetProfile(profileId);
                    if (!profile.CanUseAt((byte)monster.Rank, hpFraction) ||
                        !AttackSystem.IsReady(world, entity, profileId, tick.TickIndex))
                    {
                        continue;
                    }

                    if (dist > profile.MaxRange)
                    {
                        needCloser = true;
                    }
                    else if (dist < profile.MinRange)
                    {
                        needFarther = true;
                    }
                    else
                    {
                        float score = ScoreAttackProfile(in profile, dist, hpFraction);
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestProfileId = profileId;
                            hasBestProfile = true;
                        }
                    }
                }
            }

            bool started = false;
            if (hasBestProfile)
            {
                ref readonly AttackProfile chosen = ref _attacks.GetProfile(bestProfileId);
                Vector2 aimPos = ResolvePredictedAimPosition(entities, brain.TargetEntity, targetPos, dist, in chosen, monster.Rank, tick.DeltaTime);
                started = _attacks.TryBeginAttack(
                    world,
                    entity,
                    bestProfileId,
                    brain.TargetEntity,
                    aimPos,
                    monster.Damage * chosen.DamageMultiplier * damageMult,
                    brain.TargetLayerMask,
                    tick.TickIndex);
            }

            if (started)
            {
                continue;
            }

            Vector2 velocity;
            if (needCloser)
            {
                velocity = surround
                    ? SteerToSlot(world, physics, terrainMask, entity, pos, in brain, targetPos, behavior.SurroundRadius, speed, slotScratch, dir)
                    : dir * speed;
            }
            else if (needFarther)
            {
                _ = EnsureRetreatResolved(world, pos, dir, side, speed, ref retreatProbed, ref canRetreat, ref retreatVelocity);
                velocity = retreatVelocity;
            }
            else if (kiter)
            {
                velocity = HoldRange(world, physics, terrainMask, pos, dir, dist, _catalog.GetPreferredRange(monster.MonsterIndex), behavior, monster.Rank, side, speed, retreatVelocity);
            }
            else if (surround)
            {
                // Waiting on cooldown: drift to a free slot so the pack spreads instead of stacking on one side.
                velocity = SteerToSlot(world, physics, terrainMask, entity, pos, in brain, targetPos, behavior.SurroundRadius, speed * SlotHoldSpeedFactor, slotScratch, Vector2.Zero);
            }
            else
            {
                velocity = Vector2.Zero;
            }

            SetVelocity(world, entity, velocity);
        }
    }

    private static bool IsCrowded(
        WorldSimulation world,
        Entity entity,
        Vector2 pos,
        in AiBrainComponent brain,
        Vector2 targetPos,
        float selfDistSq,
        Span<Entity> scratch)
    {
        EntityRegistry entities = world.Entities;
        float radius = entities.HasCollider(entity) ? entities.GetCollider(entity).Radius : 8f;
        world.OverlapCircle(pos, radius * CrowdRadiusFactor, scratch, out int count);
        for (int i = 0; i < count; i++)
        {
            Entity other = scratch[i];
            if (other == entity ||
                !entities.HasTransform(other) ||
                !entities.TryGetComponent(other, out AiBrainComponent otherBrain) ||
                otherBrain.TargetEntity != brain.TargetEntity)
            {
                continue;
            }

            float otherDistSq = Vector2.DistanceSquared(entities.GetTransform(other).Position, targetPos);
            if (otherDistSq < selfDistSq - 4f || (MathF.Abs(otherDistSq - selfDistSq) <= 4f && other.Id < entity.Id))
            {
                return true;
            }
        }

        return false;
    }

    private static bool EnsureRetreatResolved(
        WorldSimulation world,
        Vector2 pos,
        Vector2 dir,
        float side,
        float speed,
        ref bool probed,
        ref bool canRetreat,
        ref Vector2 retreatVelocity)
    {
        if (!probed)
        {
            probed = true;
            canRetreat = AiSteering.TryFindOpenDirection(world, pos, -dir, RetreatProbeDistance, side, out Vector2 retreatDir);
            retreatVelocity = canRetreat ? retreatDir * (speed * RetreatSpeedFactor) : Vector2.Zero;
        }

        return canRetreat;
    }

    private static float StrafeSign(Entity entity, ulong tick, uint switchTicks) =>
        (((tick / Math.Max(1U, switchTicks)) + (uint)entity.Id) & 1UL) == 0UL ? 1f : -1f;

    private static Vector2 HoldRange(
        WorldSimulation world,
        IWorldPhysics2D? physics,
        uint terrainMask,
        Vector2 pos,
        Vector2 dir,
        float dist,
        float preferredRange,
        MonsterBehaviorDefinition behavior,
        MonsterRank rank,
        float side,
        float speed,
        Vector2 retreatVelocity)
    {
        if (dir == Vector2.Zero)
        {
            return Vector2.Zero;
        }

        if (dist > preferredRange + behavior.RangeTolerance)
        {
            return dir * (speed * ApproachSpeedFactor);
        }

        if (dist < preferredRange - behavior.RangeTolerance)
        {
            return retreatVelocity;
        }

        if (behavior.StrafeSpeedFactor <= 0f)
        {
            return Vector2.Zero;
        }

        // Circle-strafe around the target; flip to the other side when a wall or invalid terrain blocks this one.
        Vector2 tangent = new Vector2(-dir.Y, dir.X) * side;
        if (AiSteering.TryFindOpenDirection(world, pos, tangent, RetreatProbeDistance, -side, out Vector2 strafeDir) &&
            (physics is null || terrainMask == uint.MaxValue || physics.GetMoveSpeedMultiplier(pos + (strafeDir * 16f), terrainMask) > 0f))
        {
            float rankAgility = rank switch
            {
                MonsterRank.Veteran => 1.10f,
                MonsterRank.Elite => 1.20f,
                MonsterRank.Champion => 1.30f,
                MonsterRank.Mythic or MonsterRank.Boss => 1.40f,
                MonsterRank.Normal or _ => 1f,
            };
            return strafeDir * (speed * behavior.StrafeSpeedFactor * rankAgility);
        }

        return Vector2.Zero;
    }

    private static float ScoreAttackProfile(in AttackProfile profile, float dist, float hpFraction)
    {
        float score = 10f + (profile.DamageMultiplier * 10f);
        if (profile.Kind == AttackKind.Spell && hpFraction < 0.80f)
        {
            score += 24f;
        }

        if (profile.Kind == AttackKind.Leap && dist > profile.MinRange + 32f)
        {
            score += 18f;
        }

        if (profile.HalfAngleRadians >= 1.0f || profile.AreaRadius >= 48f)
        {
            score += 8f;
        }

        return score;
    }

    private static Vector2 ResolvePredictedAimPosition(
        EntityRegistry entities,
        Entity target,
        Vector2 targetPos,
        float dist,
        in AttackProfile profile,
        MonsterRank rank,
        float deltaTime)
    {
        if (!entities.HasVelocity(target))
        {
            return targetPos;
        }

        Vector2 targetVel = entities.GetVelocity(target).Linear;
        if (targetVel.LengthSquared() < 1f)
        {
            return targetPos;
        }

        float windupSeconds = profile.WindupTicks * deltaTime;
        float leadSeconds = profile.Kind switch
        {
            AttackKind.Projectile => MathF.Min(0.75f, windupSeconds + (dist / MathF.Max(120f, profile.ProjectileSpeed))),
            AttackKind.Melee => MathF.Min(0.25f, windupSeconds * 0.50f),
            AttackKind.Leap or AttackKind.Spell or _ => MathF.Min(0.55f, windupSeconds * 0.70f),
        };
        float accuracy = rank switch
        {
            MonsterRank.Veteran => 0.72f,
            MonsterRank.Elite => 0.85f,
            MonsterRank.Champion => 0.92f,
            MonsterRank.Mythic or MonsterRank.Boss => 0.98f,
            MonsterRank.Normal or _ => 0.55f,
        };

        return targetPos + (targetVel * (leadSeconds * accuracy));
    }

    private static Vector2 SteerToSlot(
        WorldSimulation world,
        IWorldPhysics2D? physics,
        uint terrainMask,
        Entity entity,
        Vector2 pos,
        in AiBrainComponent brain,
        Vector2 targetPos,
        float ringRadius,
        float speed,
        Span<Entity> scratch,
        Vector2 fallback)
    {
        Vector2 slot = AiSteering.ComputeSurroundPoint(world, entity, pos, brain.TargetEntity, targetPos, ringRadius, scratch);
        Vector2 toSlot = slot - pos;
        float lenSq = toSlot.LengthSquared();
        if (lenSq <= SlotArrivalDistance * SlotArrivalDistance)
        {
            return fallback == Vector2.Zero ? Vector2.Zero : fallback * speed;
        }

        Vector2 desiredDir = toSlot / MathF.Sqrt(lenSq);
        float side = ((entity.Id & 1) == 0) ? 1f : -1f;
        if (TryFindTerrainOpenDirection(world, physics, terrainMask, pos, desiredDir, RetreatProbeDistance, side, out Vector2 openDir))
        {
            return openDir * speed;
        }

        return fallback == Vector2.Zero ? Vector2.Zero : fallback * speed;
    }

    private static bool TryFindTerrainOpenDirection(
        WorldSimulation world,
        IWorldPhysics2D? physics,
        uint terrainMask,
        Vector2 pos,
        Vector2 preferred,
        float probeDistance,
        float sideSign,
        out Vector2 direction)
    {
        const float cos45 = 0.70710678f;
        direction = Vector2.Zero;
        if (preferred == Vector2.Zero)
        {
            return false;
        }

        float s = sideSign >= 0f ? 1f : -1f;
        Vector2 perp = new(-preferred.Y * s, preferred.X * s);
        Vector2 diag = (preferred * cos45) + (perp * cos45);
        Vector2 diagOther = (preferred * cos45) - (perp * cos45);

        return ProbeTerrainDirection(world, physics, terrainMask, pos, preferred, probeDistance, ref direction) ||
            ProbeTerrainDirection(world, physics, terrainMask, pos, diag, probeDistance, ref direction) ||
            ProbeTerrainDirection(world, physics, terrainMask, pos, diagOther, probeDistance, ref direction) ||
            ProbeTerrainDirection(world, physics, terrainMask, pos, perp, probeDistance, ref direction) ||
            ProbeTerrainDirection(world, physics, terrainMask, pos, -perp, probeDistance, ref direction);
    }

    private static bool ProbeTerrainDirection(
        WorldSimulation world,
        IWorldPhysics2D? physics,
        uint terrainMask,
        Vector2 pos,
        Vector2 dir,
        float distance,
        ref Vector2 result)
    {
        if (world.Raycast(new Ray2D(pos, dir, distance), out _))
        {
            return false;
        }

        if (physics is not null && terrainMask != uint.MaxValue && physics.GetMoveSpeedMultiplier(pos + (dir * 12f), terrainMask) <= 0f)
        {
            return false;
        }

        result = dir;
        return true;
    }

    private static bool IsTargetable(EntityRegistry entities, Entity target) =>
        target.IsValid &&
        entities.IsAlive(target) &&
        entities.HasTransform(target) &&
        (!entities.HasHealth(target) || !entities.GetHealth(target).IsDead);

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
