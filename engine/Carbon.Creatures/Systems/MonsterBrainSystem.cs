// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Systems;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Fighting;
using Carbon.Creatures.Scaling;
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
    private const float SlotHoldSpeedFactor = 0.5f;

    private readonly MonsterCatalog _catalog;
    private readonly AttackSystem _attacks;
    private readonly FightReadiness _readiness;
    private readonly FighterReader _fighters;
    private readonly PackSpreading _pack;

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
        _pack = new PackSpreading();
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
            float dist = fighter.Distance;
            float speed = fighter.Speed;
            Vector2 dir = fighter.Direction;
            MonsterBehaviorDefinition behavior = fighter.Behavior;
            float hpFraction = fighter.HealthFraction;
            float damageMult = fighter.DamageScale;
            RangeKeeping range = new(world, in fighter, _catalog.GetPreferredRange(monster.MonsterIndex));

            // Kiters (ranged / casters) restore their spacing first, sliding along walls; they only use close-range
            // fallbacks when cornered.
            if (dist < def.RetreatRange && range.CanRetreat())
            {
                world.SetLinearVelocity(entity, range.Retreat);
                continue;
            }

            bool holdFire = range.HoldsFire();

            bool surround = PackSpreading.Surrounds(behavior);
            if (surround)
            {
                Vector2 spread = _pack.MakeRoom(world, in fighter);
                if (spread != Vector2.Zero)
                {
                    world.SetLinearVelocity(entity, spread);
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
                velocity = surround ? _pack.TowardsPlace(world, in fighter, speed, dir) : dir * speed;
            }
            else if (needFarther)
            {
                velocity = range.Retreat;
            }
            else if (range.KeepsDistance)
            {
                velocity = range.HoldBand();
            }
            else if (surround)
            {
                // Waiting on cooldown: drift to a free slot so the pack spreads instead of stacking on one side.
                velocity = _pack.TowardsPlace(world, in fighter, speed * SlotHoldSpeedFactor, Vector2.Zero);
            }
            else
            {
                velocity = Vector2.Zero;
            }

            world.SetLinearVelocity(entity, velocity);
        }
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
}
