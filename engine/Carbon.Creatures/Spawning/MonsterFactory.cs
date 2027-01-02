// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Combat.Attacks;
using Carbon.Combat.Stats;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Events;
using Carbon.Creatures.Scaling;
using Carbon.Physics.Obstacles;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Creatures.Spawning;

/// <summary>
/// Assembles a fully configured monster entity (collider, health, stats, AI brain, attack state) from a definition.
/// </summary>
public static class MonsterFactory
{
    /// <summary>The terrain part of the collision mask a monster of <paramref name="def"/> spawns with.</summary>
    /// <param name="def">The species.</param>
    public static uint TerrainMaskOf(MonsterDefinition def)
    {
        ArgumentNullException.ThrowIfNull(def);
        uint mask = Collider2D.CreateCircle(def.Radius).Mask;
        if (def.WalksInLava)
        {
            mask &= ~TerrainMask.Lava;
        }

        return def.Habitat is { } habitat ? habitat.ToTerrainMask(mask) : mask;
    }

    /// <summary>Brings the monster <paramref name="birth"/> describes into the world.</summary>
    /// <param name="world">Owning world simulation.</param>
    /// <param name="catalog">Monster catalog.</param>
    /// <param name="birth">What is born, where and how.</param>
    /// <returns>The spawned entity.</returns>
    public static Entity Spawn(WorldSimulation world, MonsterCatalog catalog, in MonsterBirth birth)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(catalog);

        ushort monsterIndex = birth.MonsterIndex;
        Vector2 position = birth.Position;
        ScaledMonsterStats stats = birth.Stats;
        MonsterDefinition def = catalog.GetDefinition(monsterIndex);
        EntityRegistry entities = world.Entities;

        Entity monster = world.SpawnEntity(position, def.Radius);
        Collider2D collider = Collider2D.CreateCircle(def.Radius) with { Layer = birth.MonsterLayer };
        collider = collider with { Mask = TerrainMaskOf(def) }; // ADR-032 D14: a water creature never leaves its water

        entities.SetCollider(monster, collider);
        entities.SetVelocity(monster, new Velocity2D(Vector2.Zero));
        float maxHealth = stats.MaxHealth * catalog.Toughness.Health;
        float damage = stats.Damage * catalog.Toughness.Damage;
        entities.SetHealth(monster, new HealthComponent(maxHealth, maxHealth));

        // ADR-044: reuses a sheet released by a despawned monster before creating one.
        StatSheet sheet = entities.GetAttachmentStore<StatSheet>().GetOrAdd(monster, static () => new StatSheet());
        sheet.SetBase(StatKind.MaxHealth, maxHealth);
        sheet.SetBase(StatKind.MoveSpeed, stats.MoveSpeed);
        sheet.SetBase(StatKind.AttackPower, damage);
        sheet.SetBase(StatKind.Defense, stats.Armor);

        MonsterBehaviorDefinition behavior = def.Behavior;
        MonsterRank resolvedRank = birth.Rank ?? (def.IsBoss ? MonsterRank.Boss : (def.IsElite ? MonsterRank.Elite : MonsterRank.Normal));
        float nightAggro = resolvedRank >= MonsterRank.Elite
            ? MathF.Max(behavior.NightAggroMultiplier, 1.25f)
            : behavior.NightAggroMultiplier;

        AiBrainComponent brain = new(
            AiState.Idle,
            position,
            def.AggroRange,
            def.EngageRange,
            def.LeashRange,
            stats.MoveSpeed,
            TargetLayerMask: birth.TargetLayerMask,
            PatrolRadius: def.PatrolRadius);
        // One that hides is born hidden, seen or not: showing itself is its arrival.
        brain = behavior.EmergeTicks > 0
            ? brain.Hiding()
            : birth.IsSeen
            ? brain.Arriving(MonsterArrival.TicksOf(resolvedRank, world.Clock.TickRate))
            : brain with { State = brain.BornState() };
        entities.SetComponent(monster, brain);
        entities.SetComponent(monster, new AiTacticsComponent(
            PackId: catalog.GetPackId(monsterIndex),
            AssistRadius: behavior.AssistRadius,
            FleeHealthFraction: behavior.FleeHealthFraction,
            FleeTicks: behavior.FleeTicks,
            GiveUpTicks: behavior.GiveUpTicks,
            ThreatSwitchMargin: MathF.Max(1f, behavior.ThreatSwitchMargin) + MonsterRankSkill.Of(resolvedRank).ThreatMarginBonus,
            SurroundRadius: behavior.SurroundRadius,
            NightAggroMultiplier: nightAggro,
            NightLeashMultiplier: behavior.NightLeashMultiplier,
            EmergeTicks: behavior.EmergeTicks,
            LurksInLava: behavior.LurksInLava));
        entities.SetComponent(monster, new MonsterComponent(
            monsterIndex, stats.Level, def.IsElite || resolvedRank >= MonsterRank.Elite, damage, resolvedRank, birth.AffixMask,
            birth.Traits));
        entities.SetComponent(monster, default(AttackStateComponent));

        world.Events.Publish(new MonsterSpawnedEvent(monster, monsterIndex, stats.Level, def.IsElite || resolvedRank >= MonsterRank.Elite, stats.IsNight, position, resolvedRank) { PlainHealth = stats.MaxHealth });
        return monster;
    }
}
