// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.AI.Systems;
using Carbon.Combat.Attacks;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Spawning.Config;
using Carbon.Creatures.Systems;
using Carbon.Primitives.Random;
using Carbon.Simulation.World;

namespace Carbon.Creatures;

/// <summary>
/// Wires the creature pipeline into a <see cref="WorldSimulation"/> in the required order:
/// <c>AiBehaviorSystem -> MonsterBrainSystem -> AttackSystem -> KnockbackSystem</c> (PreUpdate) and <c>MonsterSpawnerSystem</c> (PostUpdate).
/// </summary>
public sealed class CreatureSystems
{
    private CreatureSystems(
        AiBehaviorSystem ai,
        MonsterBrainSystem brain,
        AttackSystem attacks,
        MonsterSpawnerSystem spawner,
        BossLairSystem? bossLairs,
        IReadOnlyList<BossLairSystem> landBossLairs,
        BossLairSystem? cavernBossLairs)
    {
        this.Ai = ai;
        this.Brain = brain;
        this.Attacks = attacks;
        this.Spawner = spawner;
        this.BossLairs = bossLairs;
        this.LandBossLairs = landBossLairs;
        this.CavernBossLairs = cavernBossLairs;
    }

    /// <summary>Gets the AI behavior system.</summary>
    public AiBehaviorSystem Ai { get; }

    /// <summary>Gets the monster combat decision system.</summary>
    public MonsterBrainSystem Brain { get; }

    /// <summary>Gets the attack timeline system.</summary>
    public AttackSystem Attacks { get; }

    /// <summary>Gets the spawner (set <see cref="MonsterSpawnerSystem.TimeOfDayHours"/> each tick).</summary>
    public MonsterSpawnerSystem Spawner { get; }

    /// <summary>Gets the abyss boss lairs (ADR-032 D15), or <see langword="null"/> without a lair source or <c>bossLairs</c>.</summary>
    public BossLairSystem? BossLairs { get; }

    /// <summary>Gets registered land-biome boss lair systems (ADR-048).</summary>
    public IReadOnlyList<BossLairSystem> LandBossLairs { get; }

    /// <summary>Gets the subterranean cavern boss lair system (ADR-077), or <see langword="null"/> when no cavern lair source or <c>cavernBossLairs</c> config was supplied.</summary>
    public BossLairSystem? CavernBossLairs { get; }

    /// <summary>
    /// Creates and registers the creature systems on <paramref name="world"/>.
    /// </summary>
    /// <param name="world">Target world simulation.</param>
    /// <param name="catalog">Monster catalog.</param>
    /// <param name="config">Spawning configuration.</param>
    /// <param name="surface">Spawn surface (walkability + biome).</param>
    /// <param name="worldOrigin">World origin / first player spawn point.</param>
    /// <param name="entropy">Secret roll key source for spawn rolls (ADR-026; never the world seed).</param>
    /// <param name="effects">Host attack side effects.</param>
    /// <param name="ai">Optional pre-built AI system (e.g. with a walkability grid); must not already be registered.</param>
    /// <param name="lairs">Optional boss lair source; with <c>spawning.json → bossLairs</c> it registers <see cref="BossLairSystem"/>.</param>
    /// <param name="landLairFactory">Optional factory creating <see cref="ILairSource"/> instances for land boss lairs.</param>
    /// <param name="statusCatalogProvider">Optional status effect catalog provider used to apply behavior effects (e.g. flee buff).</param>
    /// <param name="cavernLairs">Optional cavern boss lair source; with <c>spawning.json → cavernBossLairs</c> it registers <see cref="CavernBossLairs"/>.</param>
    /// <returns>The registered systems.</returns>
    public static CreatureSystems Register(
        WorldSimulation world,
        MonsterCatalog catalog,
        SpawningConfig config,
        ISpawnSurface surface,
        Vector2 worldOrigin,
        IGameplayEntropy entropy,
        IAttackEffects effects,
        AiBehaviorSystem? ai = null,
        ILairSource? lairs = null,
        Func<BossLairConfig, ILairSource>? landLairFactory = null,
        Func<Carbon.Combat.Statuses.Config.StatusEffectCatalog>? statusCatalogProvider = null,
        ILairSource? cavernLairs = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(effects);

        AiBehaviorSystem aiSystem = ai ?? new AiBehaviorSystem();
        aiSystem.IsMovementBlocked ??= static (entities, entity) =>
            entities.GetAttachmentStore<Carbon.Combat.Statuses.StatusEffectBuffer>().TryGet(entity, out Carbon.Combat.Statuses.StatusEffectBuffer? buf) &&
            buf is not null &&
            (buf.ActiveControlMask & (Carbon.Combat.Statuses.CrowdControlMask.Stunned | Carbon.Combat.Statuses.CrowdControlMask.Rooted)) != 0;
        aiSystem.IsWindingUp ??= static (entities, entity) =>
            entities.TryGetComponent(entity, out AttackStateComponent attack) && attack.Phase == Carbon.Contracts.Entities.AttackPhase.Windup;
        aiSystem.GetMoveSpeedScale ??= (entities, entity) => MoveSpeedScale(catalog, entities, entity);
        Carbon.Combat.Statuses.Config.StatusEffectCatalog? defaultStatusCatalog = null;
        aiSystem.OnFleeStarted ??= new Action<WorldSimulation, Carbon.Simulation.ECS.Entity>((w, entity) =>
        {
            if (!w.Entities.TryGetComponent(entity, out Components.MonsterComponent monster))
            {
                return;
            }

            MonsterDefinition def = catalog.GetDefinition(monster.MonsterIndex);
            if (def.Behavior.FleeStatusEffectKey is not { Length: > 0 } effectKey)
            {
                return;
            }

            Carbon.Combat.Statuses.Config.StatusEffectCatalog statusCatalog = statusCatalogProvider is not null
                ? statusCatalogProvider()
                : (defaultStatusCatalog ??= Carbon.Combat.Statuses.Config.StatusEffectCatalog.LoadShippedDefaults());
            if (!statusCatalog.TryGetByKey(effectKey, out Carbon.Combat.Statuses.Config.StatusEffectDefinition effectDef))
            {
                return;
            }

            Carbon.Combat.Statuses.StatusEffectBuffer buffer = w.Entities
                .GetAttachmentStore<Carbon.Combat.Statuses.StatusEffectBuffer>()
                .GetOrAdd(entity, static () => new Carbon.Combat.Statuses.StatusEffectBuffer());
            Carbon.Contracts.Entities.ActorVisualEffectMask beforeVisual = buffer.ActiveVisualMask;
            ushort tickRate = (ushort)Math.Clamp(w.Clock.TickRate, 1, ushort.MaxValue);
            Carbon.Combat.Statuses.ActiveStatusEffect active = Carbon.Combat.Statuses.Config.StatusEffectCatalog.CreateActive(
                effectDef,
                tickRate,
                entity,
                Carbon.Combat.Statuses.StatusSource.Monster,
                def.ArchetypeId,
                level: def.Behavior.FleeStatusEffectLevel);
            _ = buffer.ApplyOrRefresh(in active);
            if (buffer.ActiveVisualMask != beforeVisual)
            {
                w.MarkDirty(entity, Carbon.Simulation.Networking.EntityDirtyMask.Custom);
            }
        });
        AttackSystem attacks = new(catalog.AttackProfiles, effects);
        MonsterBrainSystem brain = new(catalog, attacks);
        MonsterSpawnerSystem spawner = new(catalog, config, surface, worldOrigin, entropy);

        world.RegisterSystem(aiSystem);
        world.RegisterSystem(brain);
        world.RegisterSystem(attacks);
        world.RegisterSystem(new KnockbackSystem(catalog)); // after every system that steers, before movement
        world.RegisterSystem(spawner);
        BossLairSystem? bossLairs = lairs is not null && config.BossLairs is not null
            ? new BossLairSystem(catalog, config, spawner.Scaling, lairs, worldOrigin)
            : null;
        if (bossLairs is not null)
        {
            world.RegisterSystem(bossLairs);
        }

        BossLairSystem? cavernBossLairs = cavernLairs is not null && config.CavernBossLairs is { } cavernLairConfig
            ? new BossLairSystem(catalog, config, cavernLairConfig, spawner.Scaling, cavernLairs, worldOrigin)
            : null;
        if (cavernBossLairs is not null)
        {
            world.RegisterSystem(cavernBossLairs);
        }

        List<BossLairSystem> landLairs = [];
        if (landLairFactory is not null && config.LandBossLairs.Count > 0)
        {
            for (int i = 0; i < config.LandBossLairs.Count; i++)
            {
                BossLairConfig lairConfig = config.LandBossLairs[i];
                ILairSource source = landLairFactory(lairConfig);
                BossLairSystem system = new(catalog, config, lairConfig, spawner.Scaling, source, worldOrigin);
                world.RegisterSystem(system);
                landLairs.Add(system);
            }
        }

        return new CreatureSystems(aiSystem, brain, attacks, spawner, bossLairs, landLairs, cavernBossLairs);
    }

    // The AI's own movement: status speed, and a boss's enrage. The brain composes both itself while it fights.
    private static float MoveSpeedScale(MonsterCatalog catalog, Carbon.Simulation.ECS.EntityRegistry entities, Carbon.Simulation.ECS.Entity entity)
    {
        float scale = entities.GetAttachmentStore<Carbon.Combat.Statuses.StatusEffectBuffer>().TryGet(entity, out Carbon.Combat.Statuses.StatusEffectBuffer? statuses) &&
            statuses is not null
                ? statuses.MoveSpeedScale
                : 1f;
        if (!entities.TryGetComponent(entity, out Components.MonsterComponent monster) || !entities.HasHealth(entity))
        {
            return scale;
        }

        MonsterDefinition def = catalog.GetDefinition(monster.MonsterIndex);
        Carbon.Simulation.ECS.Components.HealthComponent hp = entities.GetHealth(entity);
        return MonsterBrainSystem.IsEnraged(def, hp.Max > 0f ? hp.Current / hp.Max : 1f) ? scale * def.Enrage.SpeedMultiplier : scale;
    }
}
