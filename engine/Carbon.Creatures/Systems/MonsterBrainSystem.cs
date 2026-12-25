// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Steering;
using Carbon.AI.Systems;
using Carbon.AI.Tactics;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Fighting;
using Carbon.Creatures.Scaling;
using Carbon.Physics.Obstacles;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Systems;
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
    private readonly FightReadiness _readiness;
    private readonly FighterReader _fighters;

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
        _readiness = new FightReadiness(attacks);
        _fighters = new FighterReader(catalog);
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
        IWorldPhysics2D? physics = world.WorldPhysics;
        Span<Entity> slotScratch = stackalloc Entity[MaxSlotNeighbors];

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
            FighterCondition condition = FighterCondition.Of(entities, entity);
            if (!_readiness.MayAct(world, entity, in brain, in attack, in condition))
            {
                continue;
            }

            Fighter fighter = _fighters.Read(world, entity, in monsters[i], in brain, in condition, tick.TickIndex);
            MonsterComponent monster = fighter.Monster;
            MonsterDefinition def = fighter.Definition;
            Vector2 pos = fighter.Position;
            Vector2 targetPos = fighter.TargetPosition;
            float dist = fighter.Distance;
            uint terrainMask = fighter.TerrainMask;
            float speed = fighter.Speed;
            Vector2 dir = fighter.Direction;
            MonsterBehaviorDefinition behavior = fighter.Behavior;
            float side = fighter.Side;
            float hpFraction = fighter.HealthFraction;
            float damageMult = fighter.DamageScale;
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
                    world.SetLinearVelocity(entity, retreatVelocity);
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
                    world.SetLinearVelocity(entity, slotVelocity);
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
                AttackOrder order = new(
                    bestProfileId,
                    brain.TargetEntity,
                    monster.Damage * chosen.DamageMultiplier * damageMult,
                    brain.TargetLayerMask,
                    MonsterRankSkill.Of(monster.Rank).Accuracy);
                started = _attacks.TryBeginAttack(world, entity, in order, tick);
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

            world.SetLinearVelocity(entity, velocity);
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
            canRetreat = OpenDirection.TryFind(world, pos, -dir, RetreatProbeDistance, side, default, out Vector2 retreatDir);
            retreatVelocity = canRetreat ? retreatDir * (speed * RetreatSpeedFactor) : Vector2.Zero;
        }

        return canRetreat;
    }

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
        if (OpenDirection.TryFind(world, pos, tangent, RetreatProbeDistance, -side, default, out Vector2 strafeDir) &&
            new PassableGround(physics, terrainMask).Allows(pos + (strafeDir * 16f)))
        {
            return strafeDir * (speed * behavior.StrafeSpeedFactor * MonsterRankSkill.Of(rank).Agility);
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
        if (OpenDirection.TryFind(world, pos, desiredDir, RetreatProbeDistance, side, new PassableGround(physics, terrainMask), out Vector2 openDir))
        {
            return openDir * speed;
        }

        return fallback == Vector2.Zero ? Vector2.Zero : fallback * speed;
    }
}
