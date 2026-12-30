// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Text.Json;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Sinks;
using Carbon.Application.Bounties;
using Carbon.Application.World;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Contracts.Common.Worlds;
using Carbon.Creatures;
using Carbon.Items.Catalog;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Travel;
using Carbon.Maps.Worlds;
using Carbon.Progression.Actors;
using Carbon.Progression.Config;
using Carbon.Progression.Quests;
using Carbon.Progression.Races;
using Carbon.Progression.Skills;
using Carbon.Survival.Config;
using Carbon.Survival.Food;
using Carbon.Survival.Stamina;
using Microsoft.Extensions.Logging.Abstractions;

namespace Carbon.Testing;

/// <summary>Worlds built from <see cref="AuthoritativeWorldDependencies"/> with what a test needs filled in.</summary>
internal static class TestWorld
{
    /// <summary>The ticks in a second of every world a test builds.</summary>
    public const int TickRate = 30;

    /// <summary>The time one tick of such a world takes.</summary>
    public static readonly TimeSpan TickStep = TimeSpan.FromTicks(TimeSpan.TicksPerSecond / TickRate);

    private static readonly JourneyTimings s_journeys = WorldTemplateCatalog.LoadEmbedded().All[0].Journeys;
    private static readonly ConcurrentQueue<CarbonDatabase> s_ephemeralDatabases = new();

    internal static CarbonDatabase EphemeralDatabase => NewEphemeralDatabase();

    private static CarbonDatabase NewEphemeralDatabase()
    {
        CarbonDatabase db = CarbonDatabase.CreateInMemory();
        s_ephemeralDatabases.Enqueue(db);
        return db;
    }

    /// <summary>
    /// The overworld of the shipped catalog at 30 Hz, with the shipped rules, stores that keep nothing and no log.
    /// A test changes what it cares about with a <c>with</c> expression. No economy and no optional store means that
    /// feature is off; the rift store is there because the rift world cannot run without one.
    /// </summary>
    public static AuthoritativeWorldDependencies Dependencies(WorldSinks sinks) =>
        BuildDependencies(sinks, EphemeralDatabase);

    private static AuthoritativeWorldDependencies BuildDependencies(WorldSinks sinks, CarbonDatabase db)
    {
        NeedsConfig needs = new();
        return new AuthoritativeWorldDependencies
        {
            WorldId = "overworld",
            WorldKind = WorldKind.Overworld,
            GeneratorKind = "procedural",
            WorldSeed = 1337UL,
            TileSize = 32f,
            Frequency = 0.0008f,
            TickRate = TickRate,
            Journeys = s_journeys,
            ChunkDeltaStore = db.ChunkDeltas,
            CharacterStore = db.Characters,
            Sinks = sinks,
            Time = new ManualClock(),
            NeedsConfig = needs,
            FoodCatalog = new FoodCatalog([], needs.FoodMax),
            Economy = null,
            SingleplayerMode = false,
            SingleplayerDefaultGameMode = GameMode.Survival,
            SingleplayerCheatsOverride = null,
            RoleTracker = null,
            StructureCatalog = StructureCatalog.LoadEmbedded(),
            Creatures = CreatureContent.LoadDefault(),
            Progression = ProgressionConfig.LoadShippedDefaults(),
            TraderStock = db.TraderStocks,
            Entropy = GameplayEntropy.CreateEphemeral(TickRate),
            StatusEffects = StatusEffectLoader.ShippedDefaults(),
            Stamina = StaminaConfig.LoadShippedDefaults(),
            PropRegrowth = PropRegrowthRules.LoadEmbedded(),
            PropHarvest = PropHarvestTable.LoadEmbedded(),
            Races = RaceCatalog.LoadShippedDefaults(),
            Water = WaterRules.Default,
            Skills = SkillBookCatalog.Embedded,
            Npcs = NpcCatalog.Embedded,
            Quests = QuestCatalog.Embedded,
            Logger = NullLogger.Instance,
            NameMask = null,
            BuildPermissions = null,
            Shared = new SharedWorldState(db.Tower),
            CodexStore = null,
            TreasureStore = null,
            Farming = null,
            FarmingOdds = null,
            FarmPlots = null,
            WorldRows = db.WorldRows,
            WorldClocks = db.WorldClocks,
            RiftStore = db.Rift,
            Weather = null,
            ClosedArrivalGround = () => false,
            Doors = new ShutdownDoors(),
        };
    }

    /// <summary>The same for one world of a catalog.</summary>
    public static AuthoritativeWorldDependencies Dependencies(WorldTemplate template, WorldSinks sinks) =>
        Dependencies(sinks) with
        {
            WorldId = template.WorldId,
            WorldKind = template.WorldKind,
            GeneratorKind = template.GeneratorKind,
            WorldSeed = template.SeedOn(1337UL),
            TileSize = template.TileSize,
            Frequency = template.Frequency,
        };

    /// <summary>The same dependencies with a bounty board that keeps its contracts in <paramref name="store"/>.</summary>
    public static AuthoritativeWorldDependencies WithBounties(
        this AuthoritativeWorldDependencies dependencies, BountyStore store, GameplayEntropy? rolledWith = null, BountyBoardPolicy? policy = null)
    {
        ItemRules rules = dependencies.Economy?.ItemRules ?? ItemRules.LoadShippedDefaults();
        SharedBounties bounties = new(store, rolledWith ?? dependencies.Entropy, dependencies.Creatures, rules.ItemCatalog);
        if (policy is not null)
        {
            bounties.Service.UpdatePolicy(policy);
        }

        return dependencies with
        {
            Shared = new SharedWorldState(store.Database.Tower, bounties),
            WorldRows = store.Database.WorldRows,
        };
    }

    /// <summary>One world.</summary>
    public static AuthoritativeWorld Create(
        WorldSinks sinks, Func<AuthoritativeWorldDependencies, AuthoritativeWorldDependencies>? configure = null)
    {
        AuthoritativeWorldDependencies dependencies = Dependencies(sinks);
        return new AuthoritativeWorld(configure?.Invoke(dependencies) ?? dependencies);
    }

    /// <summary>A directory of the one world <see cref="Create"/> would make: what a test that hosts a server needs.</summary>
    public static WorldDirectory CreateDirectoryOfOne(
        WorldSinks sinks, Func<AuthoritativeWorldDependencies, AuthoritativeWorldDependencies>? configure = null)
    {
        AuthoritativeWorldDependencies dependencies = Dependencies(sinks);
        dependencies = configure?.Invoke(dependencies) ?? dependencies;
        string template = JsonSerializer.Serialize(new
        {
            journeys = new
            {
                waystoneSeconds = s_journeys.WaystoneSeconds,
                recallSeconds = s_journeys.RecallSeconds,
                balloonSeconds = s_journeys.BalloonSeconds,
                breakDistance = s_journeys.BreakDistance,
            },
            worlds = new[]
            {
                new
                {
                    worldId = dependencies.WorldId,
                    worldKind = dependencies.WorldKind.ToString(),
                    generatorKind = dependencies.GeneratorKind,
                    worldSeed = dependencies.WorldSeed,
                    tileSize = dependencies.TileSize,
                    frequency = dependencies.Frequency,
                },
            },
        });
        return new(WorldTemplateCatalog.LoadFromJson(template), _ => dependencies);
    }

    /// <summary>Every world of the shipped catalog.</summary>
    public static WorldDirectory CreateDirectory(
        WorldSinks sinks, Func<AuthoritativeWorldDependencies, AuthoritativeWorldDependencies> configure) =>
        new(WorldTemplateCatalog.LoadEmbedded(), template => configure(Dependencies(template, sinks)));
}
