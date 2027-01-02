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
        in LairSystems lairs)
    {
        this.Ai = ai;
        this.Brain = brain;
        this.Attacks = attacks;
        this.Spawner = spawner;
        (this.BossLairs, this.LandBossLairs, this.CavernBossLairs, this.UnderworldBossLairs) = lairs;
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

    /// <summary>Gets the lair system of the keeper of the Root Fire (ADR-227 D10), or <see langword="null"/> above ground.</summary>
    public BossLairSystem? UnderworldBossLairs { get; }

    /// <summary>
    /// Creates and registers the creature systems on <paramref name="world"/>.
    /// </summary>
    /// <param name="world">Target world simulation.</param>
    /// <param name="catalog">Monster catalog.</param>
    /// <param name="config">Spawning configuration.</param>
    /// <param name="ground">The ground they spawn on.</param>
    /// <param name="entropy">Secret roll key source for spawn rolls (ADR-026; never the world seed).</param>
    /// <param name="hooks">What the host gives the systems to act through.</param>
    /// <param name="lairs">Where the boss lairs are.</param>
    /// <returns>The registered systems.</returns>
    public static CreatureSystems Register(
        WorldSimulation world,
        MonsterCatalog catalog,
        SpawningConfig config,
        in SpawnGround ground,
        IGameplayEntropy entropy,
        in CreatureHooks hooks,
        in LairSources lairs = default)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(catalog);
        (ISpawnSurface surface, Vector2 worldOrigin) = ground;
        (IAttackEffects effects, Func<IAiBody, AiBehaviorSystem>? ai, Func<Carbon.Combat.Statuses.Config.StatusEffectCatalog>? statusCatalog) = hooks;
        (ILairSource? abyssLairs, Func<BossLairConfig, ILairSource>? landLairFactory, ILairSource? cavernLairs, ILairSource? underworldLairs) = lairs;
        ArgumentNullException.ThrowIfNull(effects, nameof(hooks));

        CreatureAiBody body = new(catalog, statusCatalog);
        AiBehaviorSystem aiSystem = ai?.Invoke(body) ?? new AiBehaviorSystem(body);
        AttackSystem attacks = new(catalog.AttackProfiles, effects);
        MonsterBrainSystem brain = new(catalog, attacks);
        MonsterSpawnerSystem spawner = new(catalog, config, surface, worldOrigin, entropy);

        world.RegisterSystem(aiSystem);
        world.RegisterSystem(brain);
        world.RegisterSystem(attacks);
        world.RegisterSystem(new KnockbackSystem(catalog)); // after every system that steers, before movement
        world.RegisterSystem(spawner);
        BossLairSystem? bossLairs = abyssLairs is not null && config.BossLairs is not null
            ? new BossLairSystem(catalog, config, spawner.Scaling, abyssLairs, worldOrigin)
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

        BossLairSystem? underworldBossLairs = underworldLairs is not null && config.Underworld?.BossLair is { } underworldLairConfig
            ? new BossLairSystem(
                catalog, config, underworldLairConfig, spawner.Scaling, underworldLairs, worldOrigin, UnderworldSpawningConfig.LevelOffset)
            : null;
        if (underworldBossLairs is not null)
        {
            world.RegisterSystem(underworldBossLairs);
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

        return new CreatureSystems(aiSystem, brain, attacks, spawner, new LairSystems(bossLairs, landLairs, cavernBossLairs, underworldBossLairs));
    }

    // The lair systems of every layer, handed to the constructor as one group.
    private readonly record struct LairSystems(
        BossLairSystem? Abyss, IReadOnlyList<BossLairSystem> Land, BossLairSystem? Cavern, BossLairSystem? Underworld);
}
