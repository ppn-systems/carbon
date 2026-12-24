// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Combat.Attacks;
using Carbon.Combat.Stats;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Events;
using Carbon.Creatures.Scaling;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Spatial;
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
        return def.Habitat is { } habitat ? habitat.ToTerrainMask(mask) : mask;
    }

    /// <summary>
    /// Spawns monster <paramref name="monsterIndex"/> at <paramref name="position"/> with <paramref name="stats"/>.
    /// </summary>
    /// <param name="world">Owning world simulation.</param>
    /// <param name="catalog">Monster catalog.</param>
    /// <param name="monsterIndex">Catalog index.</param>
    /// <param name="position">Spawn / home position.</param>
    /// <param name="stats">Scaled stats from <see cref="MonsterScaling.Compute"/>.</param>
    /// <param name="monsterLayer">Collider layer of the monster.</param>
    /// <param name="targetLayerMask">Collider layer mask of hostile targets.</param>
    /// <param name="spawnCell">Owning spawner cell.</param>
    /// <param name="rankOverride">Optional explicit monster rank override instead of deriving from species flags.</param>
    /// <param name="affixMask">Server-only champion affixes rolled by the spawner (bit per <c>ranks.affixes</c> entry).</param>
    /// <param name="traits">Server-only per-instance trait flags rolled at spawn.</param>
    /// <returns>The spawned entity.</returns>
    public static Entity Spawn(
        WorldSimulation world,
        MonsterCatalog catalog,
        ushort monsterIndex,
        Vector2 position,
        in ScaledMonsterStats stats,
        uint monsterLayer,
        uint targetLayerMask,
        CellCoord spawnCell = default,
        MonsterRank? rankOverride = null,
        byte affixMask = 0,
        MonsterTraits traits = MonsterTraits.None)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(catalog);

        MonsterDefinition def = catalog.GetDefinition(monsterIndex);
        EntityRegistry entities = world.Entities;

        Entity monster = world.SpawnEntity(position, def.Radius);
        Collider2D collider = Collider2D.CreateCircle(def.Radius) with { Layer = monsterLayer };
        collider = collider with { Mask = TerrainMaskOf(def) }; // ADR-032 D14: a water creature never leaves its water

        entities.SetCollider(monster, collider);
        entities.SetVelocity(monster, new Velocity2D(Vector2.Zero));
        entities.SetHealth(monster, new HealthComponent(stats.MaxHealth, stats.MaxHealth));

        // ADR-044: reuses a sheet released by a despawned monster before creating one.
        StatSheet sheet = entities.GetAttachmentStore<StatSheet>().GetOrAdd(monster, static () => new StatSheet());
        sheet.SetBase(StatKind.MaxHealth, stats.MaxHealth);
        sheet.SetBase(StatKind.MoveSpeed, stats.MoveSpeed);
        sheet.SetBase(StatKind.AttackPower, stats.Damage);
        sheet.SetBase(StatKind.Defense, stats.Armor);

        MonsterBehaviorDefinition behavior = def.Behavior;
        MonsterRank resolvedRank = rankOverride ?? (def.IsBoss ? MonsterRank.Boss : (def.IsElite ? MonsterRank.Elite : MonsterRank.Normal));
        float rankMarginBonus = resolvedRank switch
        {
            MonsterRank.Elite => 0.10f,
            MonsterRank.Champion => 0.18f,
            MonsterRank.Mythic or MonsterRank.Boss => 0.25f,
            MonsterRank.Normal or MonsterRank.Veteran or _ => 0f,
        };
        float nightAggro = resolvedRank >= MonsterRank.Elite
            ? MathF.Max(behavior.NightAggroMultiplier, 1.25f)
            : behavior.NightAggroMultiplier;

        entities.SetComponent(monster, new AiBrainComponent(
            def.PatrolRadius > 0f ? AiState.Patrol : AiState.Idle,
            position,
            def.AggroRange,
            def.EngageRange,
            def.LeashRange,
            stats.MoveSpeed,
            TargetLayerMask: targetLayerMask,
            PatrolRadius: def.PatrolRadius,
            ExternalAttackControl: true));
        entities.SetComponent(monster, new AiTacticsComponent(
            PackId: catalog.GetPackId(monsterIndex),
            AssistRadius: behavior.AssistRadius,
            FleeHealthFraction: behavior.FleeHealthFraction,
            FleeTicks: behavior.FleeTicks,
            GiveUpTicks: behavior.GiveUpTicks,
            ThreatSwitchMargin: MathF.Max(1f, behavior.ThreatSwitchMargin) + rankMarginBonus,
            SurroundRadius: behavior.SurroundRadius,
            NightAggroMultiplier: nightAggro,
            NightLeashMultiplier: behavior.NightLeashMultiplier));
        entities.SetComponent(monster, new MonsterComponent(monsterIndex, stats.Level, def.IsElite || resolvedRank >= MonsterRank.Elite, stats.Damage, spawnCell, resolvedRank, affixMask, traits));
        entities.SetComponent(monster, default(AttackStateComponent));

        world.PublishEvent(new MonsterSpawnedEvent(monster, monsterIndex, stats.Level, def.IsElite || resolvedRank >= MonsterRank.Elite, stats.IsNight, position, resolvedRank));
        return monster;
    }
}
