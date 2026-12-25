// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Systems;
using Carbon.Combat.Attacks;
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
/// <see cref="AiState.Attack"/> it picks an attack that is ready and in reach, otherwise positions the monster by
/// <see cref="MonsterBehaviorDefinition.Role"/>: ranged monsters and casters back off below
/// <see cref="MonsterDefinition.RetreatRange"/> (sliding along walls), hold their preferred range and strafe between
/// shots; melee monsters close in to distinct surround slots. Attacks are interrupted when the brain leashes home,
/// flees, or loses its target.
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
    private readonly AttackPicking _picking;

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
        _picking = new AttackPicking(catalog, attacks);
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
            this.Fight(world, in fighter, tick);
        }
    }

    // One fighter's tick: make room for itself, else strike, else move where its attacks or its role want it.
    private void Fight(WorldSimulation world, in Fighter fighter, FixedTickArgs tick)
    {
        RangeKeeping range = new(world, in fighter, _catalog.GetPreferredRange(fighter.Monster.MonsterIndex));

        // Kiters (ranged / casters) restore their spacing first, sliding along walls; they only use close-range
        // fallbacks when cornered.
        if (fighter.Distance < fighter.Definition.RetreatRange && range.CanRetreat())
        {
            world.SetLinearVelocity(fighter.Entity, range.Retreat);
            return;
        }

        bool holdsFire = range.HoldsFire();

        // Crowded melee monsters spread around a closer/lower-id ally unless trapped by terrain/walls.
        bool surrounds = PackSpreading.Surrounds(fighter.Behavior);
        if (surrounds)
        {
            Vector2 spread = _pack.MakeRoom(world, in fighter);
            if (spread != Vector2.Zero)
            {
                world.SetLinearVelocity(fighter.Entity, spread);
                return;
            }
        }

        AttackChoice choice = holdsFire ? new AttackChoice(null, Footing.Farther) : _picking.Pick(world, in fighter, tick.TickIndex);
        if (choice.ProfileId is ushort profileId && this.TryStrike(world, in fighter, profileId, tick))
        {
            return;
        }

        Vector2 velocity = choice.Footing switch
        {
            Footing.Closer => surrounds
                ? _pack.TowardsPlace(world, in fighter, fighter.Speed, fighter.Direction)
                : fighter.Direction * fighter.Speed,
            Footing.Farther => range.Retreat,
            Footing.Stay or _ => this.Wait(world, in fighter, ref range),
        };
        world.SetLinearVelocity(fighter.Entity, velocity);
    }

    // Nothing asks it to move: a shooter holds its band, and a pack waiting on cooldown drifts to free places so that it
    // spreads instead of stacking on one side.
    private Vector2 Wait(WorldSimulation world, in Fighter fighter, ref RangeKeeping range)
    {
        if (range.KeepsDistance)
        {
            return range.HoldBand();
        }

        return PackSpreading.Surrounds(fighter.Behavior)
            ? _pack.TowardsPlace(world, in fighter, fighter.Speed * SlotHoldSpeedFactor, Vector2.Zero)
            : Vector2.Zero;
    }

    private bool TryStrike(WorldSimulation world, in Fighter fighter, ushort profileId, FixedTickArgs tick)
    {
        ref readonly AttackProfile profile = ref _attacks.GetProfile(profileId);
        AttackOrder order = new(
            profileId,
            fighter.Target,
            fighter.Monster.Damage * profile.DamageMultiplier * fighter.DamageScale,
            fighter.TargetLayerMask,
            MonsterRankSkill.Of(fighter.Monster.Rank).Accuracy);
        return _attacks.TryBeginAttack(world, fighter.Entity, in order, tick);
    }
}
