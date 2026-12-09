// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Combat.Statuses;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Events;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Systems;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Creatures.Spawning.Config;

namespace Carbon.Creatures.Tests;

/// <summary>
/// Regression tests for village/building spawn exclusion, rare random slime root trait rolls,
/// and low-HP slime flee speed amplification.
/// </summary>
public sealed class SlimeAndVillageSpawnTests
{
    private const float TileSize = 32f;

    [Fact]
    public void ChunkWorldSpawnSurface_RejectsVillageAreaStructuresAndRoofedInteriors()
    {
        ProceduralWorldGenerator gen = new(42UL);
        PointOfInterest? village = null;
        for (int sy = -3; sy <= 3 && village is null; sy++)
        {
            for (int sx = -3; sx <= 3; sx++)
            {
                PointOfInterest poi = gen.Landmarks.GetSite(sx, sy);
                if (poi.Type is PointOfInterestKind.RiverVillage or PointOfInterestKind.SwampVillage or PointOfInterestKind.DesertVillage or PointOfInterestKind.SnowVillage)
                {
                    village = poi;
                    break;
                }
            }
        }

        village.Should().NotBeNull("seed 42 generates a village near origin");
        PointOfInterest v = village!.Value;
        ChunkWorld2D world = new(gen, TileSize);
        Vector2 villageCenterWorld = new((v.TileX + 0.5f) * TileSize, (v.TileY + 0.5f) * TileSize);
        world.UpdateAroundPosition(villageCenterWorld, chunkRadius: 2, evictionRadius: 4);

        ChunkWorldSpawnSurface surface = new(world, villageSafeMarginTiles: 20);
        surface.TrySampleSpawnBiome(villageCenterWorld, out _).Should().BeFalse("monsters never spawn inside a village");

        Vector2 edgeMarginPos = new((v.TileX + v.Radius + 10.5f) * TileSize, (v.TileY + 0.5f) * TileSize);
        surface.TrySampleSpawnBiome(edgeMarginPos, out _).Should().BeFalse("monsters never spawn within villageSafeMarginTiles of a village");

        // Built enclosed room far outside villages must also block both land and water sampling.
        StructureCatalog structures = StructureCatalog.LoadEmbedded();
        structures.TryGet(StructureKind.WoodWall, out StructureDefinition wallDef).Should().BeTrue();
        structures.TryGet(StructureKind.WoodDoor, out StructureDefinition doorDef).Should().BeTrue();
        int roomX = 4000;
        int roomY = 4000;
        for (int y = roomY; y <= roomY + 3; y++)
        {
            for (int x = roomX; x <= roomX + 3; x++)
            {
                if (x == roomX || x == roomX + 3 || y == roomY || y == roomY + 3)
                {
                    StructureTile tile = (x == roomX + 1 && y == roomY + 3) ? doorDef.CreateTile() : wallDef.CreateTile();
                    world.Buildings.PlaceStructure(x, y, in tile);
                }
            }
        }

        Vector2 wallPos = new((roomX + 0.5f) * TileSize, (roomY + 0.5f) * TileSize);
        Vector2 interiorPos = new((roomX + 1.5f) * TileSize, (roomY + 1.5f) * TileSize);
        surface.TrySampleSpawnBiome(wallPos, out _).Should().BeFalse("monsters must not spawn on walls or doors");
        surface.TrySampleSpawnWater(wallPos, out _).Should().BeFalse();
        surface.TrySampleSpawnBiome(interiorPos, out _).Should().BeFalse("monsters must not spawn inside roofed interiors");
        surface.TrySampleSpawnWater(interiorPos, out _).Should().BeFalse();
    }

    [Fact]
    public void WildSlime_WhenLowHp_GainsWarHasteFleeingFasterAndStronger()
    {
        CreatureContent content = CreatureContent.LoadDefault();
        MonsterDefinition slimeDef = content.Catalog.GetDefinition(content.Catalog.GetIndex("wild_slime"));
        slimeDef.Behavior.FleeStatusEffectKey.Should().Be("war_haste");
        slimeDef.Behavior.FleeStatusEffectLevel.Should().Be(3);

        WorldSimulation world = new(tickRate: 30);
        world.RegisterSystem(new StatusEffectSystem());
        CreatureSystems.Register(
            world,
            content.Catalog,
            content.Spawning,
            new OpenGrassSurface(),
            new Vector2(-1_000_000f, 0f),
            TestGameplayKeys.Entropy(7UL),
            new TestCreatureAttackEffects());

        Entity player = world.SpawnEntity(new Vector2(200f, 200f), radius: 7f);
        world.Entities.SetCollider(player, Collider2D.CreateCircle(7f) with { Layer = content.Spawning.TargetLayerMask });
        world.Entities.SetHealth(player, new HealthComponent(1000f, 1000f));

        ScaledMonsterStats stats = new(Level: 1, BandIndex: 0, MaxHealth: 100f, Damage: 10f, Armor: 0f, MoveSpeed: 100f, IsNight: false);
        Entity slime = MonsterFactory.Spawn(
            world,
            content.Catalog,
            content.Catalog.GetIndex("wild_slime"),
            new Vector2(220f, 200f),
            in stats,
            monsterLayer: content.Spawning.MonsterLayer,
            targetLayerMask: content.Spawning.TargetLayerMask);

        world.Entities.SetHealth(slime, new HealthComponent(10f, 100f));
        for (int i = 0; i < 4; i++)
        {
            ulong tick = (ulong)i + 1UL;
            world.Tick(new FixedTickArgs(tick, 1f / 30f, tick / 30.0));
        }

        AiBrainComponent brain = world.Entities.GetComponent<AiBrainComponent>(slime);
        brain.State.Should().Be(AiState.Flee);
        StatusEffectBuffer buffer = world.Entities.GetAttachmentStore<StatusEffectBuffer>().GetOrAdd(slime, static () => new StatusEffectBuffer());
        buffer.TryGet(16, out ActiveStatusEffect warHaste).Should().BeTrue("low-HP wild_slime gains war_haste");
        warHaste.Level.Should().Be(3);
        buffer.MoveSpeedScale.Should().BeApproximately(1.38f, 1e-3f);
        buffer.DamageDealtMultiplier.Should().BeApproximately(1.28f, 1e-3f);
        float speed = world.Entities.GetVelocity(slime).Linear.Length();
        speed.Should().BeGreaterThan(stats.MoveSpeed * 1.3f, "war_haste accelerates fleeing speed");
    }

    [Fact]
    public void MonsterSpawnerSystem_RollsRareSlimedTraitOnOnlyASubsetOfSlimes()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        SpawningConfig config = BuildSlimeSpawnConfig();
        WorldSimulation world = new(tickRate: 30);
        MonsterSpawnerSystem spawner = new(catalog, config, new OpenGrassSurface(), Vector2.Zero, TestGameplayKeys.Entropy(99UL));
        world.RegisterSystem(spawner);

        for (int i = 0; i < 8; i++)
        {
            Entity anchor = world.SpawnEntity(new Vector2(4000f + (i * 2200f), 4000f), radius: 7f);
            world.Entities.SetComponent(anchor, default(SpawnAnchorComponent));
        }

        List<MonsterTraits> spawnedTraits = [];
        for (int t = 1; t <= 400; t++)
        {
            world.ClearEvents<MonsterSpawnedEvent>();
            world.Tick(new FixedTickArgs((ulong)t, 1f / 30f, t / 30.0));
            ReadOnlySpan<MonsterSpawnedEvent> events = world.ReadEvents<MonsterSpawnedEvent>();
            for (int i = 0; i < events.Length; i++)
            {
                spawnedTraits.Add(world.Entities.GetComponent<MonsterComponent>(events[i].Monster).Traits);
            }
        }

        spawnedTraits.Count.Should().BeGreaterThanOrEqualTo(15, "enough slimes should spawn to observe rare trait distribution");
        int rareCount = 0;
        for (int i = 0; i < spawnedTraits.Count; i++)
        {
            if (spawnedTraits[i].HasFlag(MonsterTraits.RareProc))
            {
                rareCount++;
            }
        }

        rareCount.Should().BeGreaterThan(0, "some slimes must roll the rare slimed trait");
        rareCount.Should().BeLessThan(spawnedTraits.Count, "only a minority of random slimes should carry slimed");
    }

    [Fact]
    public void ChunkWorldSpawnSurface_CampfireCreatesAntiSpawnWard_UntilDemolished()
    {
        ProceduralWorldGenerator gen = new(42UL);
        ChunkWorld2D world = new(gen, TileSize);
        int tx = 4100;
        int ty = 4100;
        Vector2 wardedPos = new((tx + 5.5f) * TileSize, (ty + 0.5f) * TileSize);
        world.UpdateAroundPosition(wardedPos, chunkRadius: 2, evictionRadius: 4);

        ChunkWorldSpawnSurface surface = new(world, villageSafeMarginTiles: 0, campfireSafeMarginTiles: 10);
        world.Buildings.ForcePlaceStructure(tx, ty, StructureKind.Campfire);

        surface.TrySampleSpawnBiome(wardedPos, out _).Should().BeFalse("monsters never spawn within campfireSafeMarginTiles of an intact campfire");

        Vector2 outsideWardPos = new((tx + 12.5f) * TileSize, (ty + 0.5f) * TileSize);
        bool outsideAllowed = surface.TrySampleSpawnBiome(outsideWardPos, out _);
        outsideAllowed.Should().BeTrue("tiles outside the campfire ward remain eligible");

        world.Buildings.TryDemolishStructure(tx, ty).Should().BeTrue();
        surface.TrySampleSpawnBiome(wardedPos, out _).Should().BeTrue("demolishing a campfire removes its anti-spawn ward");
    }

    [Fact]
    public void MonsterSpawnerSystem_DespawnsIdleFarMonsters_WithoutDespawningEngagedOnes()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        SpawningConfig cfg = BuildSlimeSpawnConfig();
        cfg.MinSpawnDistanceFromAnchor = 256f;
        cfg.MaxSpawnDistanceFromAnchor = 1000f;
        cfg.DespawnDistanceFromAnchor = 1400f;
        cfg.DespawnIdleTicks = 20;
        cfg.RespawnDelayTicks = 1800;

        WorldSimulation world = new(tickRate: 30);
        MonsterSpawnerSystem spawner = new(catalog, cfg, new OpenGrassSurface(), Vector2.Zero, TestGameplayKeys.Entropy(77UL));
        world.RegisterSystem(spawner);

        Vector2 startAnchor = new(5000f, 5000f);
        Entity anchor = world.SpawnEntity(startAnchor, radius: 7f);
        world.Entities.SetComponent(anchor, default(SpawnAnchorComponent));

        for (int t = 1; t <= 120; t++)
        {
            world.Tick(new FixedTickArgs((ulong)t, 1f / 30f, t / 30.0));
        }

        ComponentPool<MonsterComponent> pool = world.Entities.GetPool<MonsterComponent>();
        pool.EntitySlots.Length.Should().BeGreaterThanOrEqualTo(3, "anchor spawns idle slimes around startAnchor");

        Entity engagedMob = world.Entities.GetEntity(pool.EntitySlots[0]);
        Entity idleMob = world.Entities.GetEntity(pool.EntitySlots[1]);
        ref AiBrainComponent engagedBrain = ref world.Entities.GetComponent<AiBrainComponent>(engagedMob);
        engagedBrain = engagedBrain with { State = AiState.Chase };

        // Move anchor far away beyond DespawnDistanceFromAnchor and hold idleMob distant for > DespawnIdleTicks.
        world.Entities.SetTransform(anchor, new Transform2D(new Vector2(20_000f, 5000f)));
        for (int t = 121; t <= 180; t++)
        {
            world.Tick(new FixedTickArgs((ulong)t, 1f / 30f, t / 30.0));
        }

        world.Entities.IsAlive(idleMob).Should().BeFalse("abandoned idle monsters despawn when the player moves far away");
        world.Entities.IsAlive(engagedMob).Should().BeTrue("monsters actively chasing/fighting are never distance-despawned");

        // Returning before RespawnDelayTicks yields fresh spawns right away instead of empty cells.
        world.Entities.SetTransform(anchor, new Transform2D(startAnchor));
        world.ClearEvents<MonsterSpawnedEvent>();
        spawner.RequestScan();
        world.Tick(new FixedTickArgs(181UL, 1f / 30f, 181.0 / 30.0));
        world.ReadEvents<MonsterSpawnedEvent>().Length.Should().BeGreaterThan(0);
    }

    [Fact]
    public void MonsterSpawnerSystem_CircularHorizonAndPackSpawning_RespectCellCaps()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        SpawningConfig cfg = BuildSlimeSpawnConfig();
        cfg.MinSpawnDistanceFromAnchor = 300f;
        cfg.MaxSpawnDistanceFromAnchor = 950f;
        cfg.DespawnDistanceFromAnchor = 1500f;
        cfg.PackSpawnChance = 1f;
        cfg.MaxPackExtra = 2;
        cfg.PackMinRadius = 44f;
        cfg.PackMaxRadius = 104f;
        cfg.BaseCellCap = 3;

        WorldSimulation world = new(tickRate: 30);
        MonsterSpawnerSystem spawner = new(catalog, cfg, new OpenGrassSurface(), Vector2.Zero, TestGameplayKeys.Entropy(55UL));
        world.RegisterSystem(spawner);

        Vector2 anchorPos = new(6000f, 6000f);
        Entity anchor = world.SpawnEntity(anchorPos, radius: 7f);
        world.Entities.SetComponent(anchor, default(SpawnAnchorComponent));

        List<MonsterSpawnedEvent> spawned = [];
        for (int t = 1; t <= 90; t++)
        {
            world.ClearEvents<MonsterSpawnedEvent>();
            world.Tick(new FixedTickArgs((ulong)t, 1f / 30f, t / 30.0));
            ReadOnlySpan<MonsterSpawnedEvent> evts = world.ReadEvents<MonsterSpawnedEvent>();
            for (int i = 0; i < evts.Length; i++)
            {
                spawned.Add(evts[i]);
            }
        }

        spawned.Count.Should().BeGreaterThanOrEqualTo(4);
        foreach (MonsterSpawnedEvent evt in spawned)
        {
            float d = Vector2.Distance(evt.Position, anchorPos);
            d.Should().BeInRange(cfg.MinSpawnDistanceFromAnchor, cfg.MaxSpawnDistanceFromAnchor, "spawns stay inside the circular anchor ring");
        }

        Dictionary<Carbon.Simulation.Spatial.CellCoord, int> perCell = [];
        ComponentPool<MonsterComponent> pool = world.Entities.GetPool<MonsterComponent>();
        for (int i = 0; i < pool.EntitySlots.Length; i++)
        {
            Carbon.Simulation.Spatial.CellCoord c = pool.AsSpan()[i].SpawnCell;
            perCell[c] = perCell.GetValueOrDefault(c) + 1;
        }

        perCell.Values.Should().OnlyContain(count => count <= spawner.GetCellCap());
    }

    private static SpawningConfig BuildSlimeSpawnConfig()
    {
        SpawningConfig src = CreatureTestData.LoadSpawning();
        SpawningConfig cfg = src.WithSafeZoneRadius(100f);
        cfg.SpawnIntervalTicks = 1;
        cfg.ScanIntervalTicks = 1;
        cfg.RespawnDelayTicks = 1;
        cfg.BaseCellCap = 3;
        cfg.DayEliteChance = 0f;
        cfg.SpawnTables =
        [
            new SpawnTable
            {
                Biome = BiomeKind.LushPlains,
                Entries = [new SpawnTableEntry { Monster = "wild_slime", Weight = 100f }],
            },
        ];
        return cfg;
    }

    private sealed class OpenGrassSurface : ISpawnSurface
    {
        public bool TrySampleSpawnBiome(Vector2 worldPosition, out BiomeKind biome)
        {
            biome = BiomeKind.LushPlains;
            return true;
        }

        public bool TrySampleSpawnWater(Vector2 worldPosition, out WaterDepthTier tier)
        {
            tier = WaterDepthTier.Dry;
            return false;
        }
    }
}
