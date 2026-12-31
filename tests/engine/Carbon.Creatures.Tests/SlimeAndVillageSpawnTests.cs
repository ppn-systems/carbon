// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Maps.Building;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Events;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Systems;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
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
            new SpawnGround(new OpenGrassSurface(), new Vector2(-1_000_000f, 0f)),
            TestGameplayKeys.Entropy(7UL),
            new CreatureHooks(new TestCreatureAttackEffects()));

        Entity player = world.SpawnEntity(new Vector2(200f, 200f), radius: 7f);
        world.Entities.SetCollider(player, Collider2D.CreateCircle(7f) with { Layer = content.Spawning.TargetLayerMask });
        world.Entities.SetHealth(player, new HealthComponent(1000f, 1000f));

        ScaledMonsterStats stats = new(Level: 1, BandIndex: 0, MaxHealth: 100f, Damage: 10f, Armor: 0f, MoveSpeed: 100f, IsNight: false);
        Entity slime = MonsterFactory.Spawn(world, content.Catalog,
            new MonsterBirth(
                content.Catalog.GetIndex("wild_slime"), new Vector2(220f, 200f), stats, MonsterLayer: content.Spawning.MonsterLayer,
                TargetLayerMask: content.Spawning.TargetLayerMask));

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
        warHaste.Values.Level.Should().Be(3);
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
            world.Events.Clear<MonsterSpawnedEvent>();
            world.Tick(new FixedTickArgs((ulong)t, 1f / 30f, t / 30.0));
            ReadOnlySpan<MonsterSpawnedEvent> events = world.Events.Read<MonsterSpawnedEvent>();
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
    public void ChunkWorldSpawnSurface_CampfireLightKeepsMonstersOut_UntilDemolished()
    {
        ProceduralWorldGenerator gen = new(42UL);
        ChunkWorld2D world = new(gen, TileSize);
        int tx = 4100;
        int ty = 4100;
        Vector2 litPos = new((tx + 5.5f) * TileSize, (ty + 0.5f) * TileSize);
        world.UpdateAroundPosition(litPos, chunkRadius: 2, evictionRadius: 4);

        ChunkWorldSpawnSurface surface = new(world, villageSafeMarginTiles: 0);
        world.Buildings.ForcePlaceStructure(tx, ty, StructureKind.Campfire);

        surface.TrySampleSpawnBiome(litPos, out _).Should().BeFalse("monsters never spawn in the light of a campfire");
        surface.TrySampleSpawnBiome(new Vector2((tx + 12.5f) * TileSize, (ty + 0.5f) * TileSize), out _)
            .Should().BeTrue("tiles beyond its 10 tiles stay eligible");

        world.Buildings.TryDemolishStructure(tx, ty).Should().BeTrue();
        surface.TrySampleSpawnBiome(litPos, out _).Should().BeTrue("a demolished campfire gives no light");
    }

    private static SpawningConfig BuildSlimeSpawnConfig()
    {
        SpawningConfig src = CreatureTestData.LoadSpawning();
        return src.WithSafeZoneRadius(100f) with
        {
            ScanIntervalTicks = 1,
            DayEliteChance = 0f,
            SpawnTables =
            [
                new SpawnTable
                {
                    Biome = BiomeKind.LushPlains,
                    Entries = [new SpawnTableEntry { Monster = "wild_slime", Weight = 100f }],
                },
            ],
        };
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
