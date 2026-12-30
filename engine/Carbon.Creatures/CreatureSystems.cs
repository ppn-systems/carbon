// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.AI.States;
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
    /// <param name="ai">Optional factory of the AI system (e.g. with a walkability grid), given the creatures' body.</param>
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
        Func<IAiBody, AiBehaviorSystem>? ai = null,
        ILairSource? lairs = null,
        Func<BossLairConfig, ILairSource>? landLairFactory = null,
        Func<Carbon.Combat.Statuses.Config.StatusEffectCatalog>? statusCatalogProvider = null,
        ILairSource? cavernLairs = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(effects);

        CreatureAiBody body = new(catalog, statusCatalogProvider);
        AiBehaviorSystem aiSystem = ai?.Invoke(body) ?? new AiBehaviorSystem(body);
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
}
