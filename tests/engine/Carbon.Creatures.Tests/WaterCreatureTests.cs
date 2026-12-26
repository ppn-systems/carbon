// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Events;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Systems;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using Carbon.Physics.Obstacles;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Creatures.Spawning.Config;

namespace Carbon.Creatures.Tests;

/// <summary>ADR-032 D14: water creatures spawn in their depth tiers and never leave them.</summary>
public sealed class WaterCreatureTests
{
    private const float Tile = 32f;
    private const int Row = 8;

    // Level 25+ (outer frontier), so every water creature's level range is open.
    private static readonly Vector2 s_farSea = new(40_000f, 0f);

    [Theory]
    [InlineData(WaterDepthTier.Shore)]
    [InlineData(WaterDepthTier.Shallow)]
    [InlineData(WaterDepthTier.Medium)]
    [InlineData(WaterDepthTier.Deep)]
    [InlineData(WaterDepthTier.Abyss)]
    public void Update_WaterOfATier_SpawnsOnlyCreaturesLivingInThatTier(WaterDepthTier tier)
    {
        List<MonsterSpawnedEvent> spawns = RunSpawner(new FixedWaterSurface(tier), out MonsterCatalog catalog);

        spawns.Should().NotBeEmpty($"{tier} water has creatures");
        foreach (MonsterSpawnedEvent spawn in spawns)
        {
            MonsterDefinition def = catalog.GetDefinition(spawn.MonsterIndex);
            def.Habitat.Should().NotBeNull($"'{def.Id}' spawned in {tier} water, so it must be a water creature");
            def.Habitat!.Value.Contains(tier).Should().BeTrue($"'{def.Id}' does not live in {tier} water");
        }
    }

    [Fact]
    public void Update_Land_NeverSpawnsWaterCreatures()
    {
        List<MonsterSpawnedEvent> spawns = RunSpawner(new FixedBiomeSampler(BiomeKind.BeachSand), out MonsterCatalog catalog);

        spawns.Should().NotBeEmpty();
        spawns.Should().OnlyContain(s => catalog.GetDefinition(s.MonsterIndex).Habitat == null, "a land spawn point never yields a water creature");
    }

    [Fact]
    public void Constructor_LandTableListingAWaterCreature_Throws()
    {
        SpawningConfig config = CreatureTestData.LoadSpawning();
        config = config with { SpawnTables = [.. config.SpawnTables, new SpawnTable { Biome = BiomeKind.ShallowWater, Entries = [new SpawnTableEntry { Monster = "shore_crab", Weight = 1f }] }] };

        Action create = () => _ = new MonsterSpawnerSystem(CreatureTestData.LoadCatalog(), config, new FixedBiomeSampler(BiomeKind.LushPlains), Vector2.Zero, TestGameplayKeys.Entropy(1UL));

        create.Should().Throw<ArgumentException>().WithMessage("*shore_crab*");
    }

    [Fact]
    public void Constructor_WaterTableListingACreatureOfOtherWater_Throws()
    {
        SpawningConfig config = CreatureTestData.LoadSpawning();
        config = config with { WaterSpawnTables = [.. config.WaterSpawnTables.Where(t => t.Tier != WaterDepthTier.Abyss), new WaterSpawnTable { Tier = WaterDepthTier.Abyss, Entries = [new SpawnTableEntry { Monster = "shore_crab", Weight = 1f }] }] };

        Action create = () => _ = new MonsterSpawnerSystem(CreatureTestData.LoadCatalog(), config, new FixedBiomeSampler(BiomeKind.LushPlains), Vector2.Zero, TestGameplayKeys.Entropy(1UL));

        create.Should().Throw<ArgumentException>().WithMessage("*shore_crab*");
    }

    [Fact]
    public void Spawn_WaterCreature_HasAColliderBoundToItsHabitat()
    {
        WorldSimulation world = new(tickRate: 30);
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        Entity eel = Spawn(world, catalog, "abyss_eel", Vector2.Zero);
        Entity slime = Spawn(world, catalog, "wild_slime", Vector2.Zero);

        uint eelMask = world.Entities.GetCollider(eel).Mask;
        TerrainMask.IsWaterBound(eelMask).Should().BeTrue();
        TerrainMask.AllowsWaterTier(eelMask, (int)WaterDepthTier.Deep).Should().BeTrue();
        TerrainMask.AllowsWaterTier(eelMask, (int)WaterDepthTier.Abyss).Should().BeTrue();
        TerrainMask.AllowsWaterTier(eelMask, (int)WaterDepthTier.Medium).Should().BeFalse();
        TerrainMask.AllowsWaterTier(eelMask, (int)WaterDepthTier.Dry).Should().BeFalse();
        TerrainMask.IsWaterBound(world.Entities.GetCollider(slime).Mask).Should().BeFalse("land monsters keep walking");
    }

    [Fact]
    public void Knockback_TowardsDryLand_KeepsAWaterCreatureInItsWater()
    {
        LakeArena arena = new();
        Entity eel = arena.SpawnMonster("abyss_eel", Centre(9)); // Deep from tile 9; Medium, not its water, west of it
        float westEdge = 9 * Tile;

        arena.World.Entities.SetComponent(eel, new KnockbackComponent(new Vector2(-600f, 0f), KnockbackComponent.DurationTicks));
        for (int t = 0; t < KnockbackComponent.DurationTicks; t++)
        {
            arena.StepTick();
        }

        arena.Position(eel).X.Should().BeInRange(westEdge, Centre(9).X - 5f, "it moved, and stopped at the edge of its water");
    }

    [Theory]
    [InlineData("shore_crab", 7, 3)]
    [InlineData("abyss_eel", 11, 8)]
    public void Tick_ChasingAPlayerOutOfItsWater_ApproachesButNeverLeavesIt(string id, int spawnColumn, int playerColumn)
    {
        LakeArena arena = new();
        Entity creature = arena.SpawnMonster(id, Centre(spawnColumn));
        Entity player = arena.SpawnPlayer(Centre(playerColumn));
        WaterHabitat habitat = arena.Catalog.GetDefinition(arena.Catalog.GetIndex(id)).Habitat!.Value;
        float start = arena.Distance(creature, player);
        float closest = start;

        for (int t = 0; t < 360; t++)
        {
            arena.StepTick();
            WaterDepthTier under = arena.Map.Water.GetWaterTierAt(arena.Position(creature));
            habitat.Contains(under).Should().BeTrue($"'{id}' left its water for {under} at tick {t} ({arena.Position(creature) / Tile})");
            closest = MathF.Min(closest, arena.Distance(creature, player));
        }

        closest.Should().BeLessThan(start - Tile, $"'{id}' chases the player up to the edge of its water");
    }

    [Theory]
    [InlineData("abyss_eel", 11, 9)]
    [InlineData("abyss_leviathan", 12, 11)]
    public void Tick_PlayerDivingNearby_IsSeenThroughTheDeepWaterAndAttacked(string id, int spawnColumn, int playerColumn)
    {
        // Deep water is solid to the terrain raycast; a creature of the deep must still see a diver in it.
        LakeArena arena = new();
        Entity creature = arena.SpawnMonster(id, Centre(spawnColumn));
        Entity player = arena.SpawnPlayer(Centre(playerColumn));
        float full = arena.World.Entities.GetHealth(player).Current;
        bool targeted = false;

        for (int t = 0; t < 240 && arena.World.Entities.GetHealth(player).Current >= full; t++)
        {
            arena.StepTick();
            targeted |= arena.World.Entities.GetComponent<AiBrainComponent>(creature).TargetEntity == player;
        }

        targeted.Should().BeTrue($"'{id}' must notice a diver {spawnColumn - playerColumn} tiles away");
        arena.World.Entities.GetHealth(player).Current.Should().BeLessThan(full, $"'{id}' attacks the diver");
    }

    [Fact]
    public void Tick_ShoreCrabWithPlayerAtDryShoreEdge_EntersAttackAndDamagesPlayerWithoutLeavingWater()
    {
        LakeArena arena = new();
        Entity crab = arena.SpawnMonster("shore_crab", Centre(7));
        // Col 5 is Dry land right next to Shore col 6 (boundary at x = 6 * Tile).
        Entity player = arena.SpawnPlayer(new Vector2((5 + 0.85f) * Tile, (Row + 0.5f) * Tile));
        WaterHabitat habitat = arena.Catalog.GetDefinition(arena.Catalog.GetIndex("shore_crab")).Habitat!.Value;
        float full = arena.World.Entities.GetHealth(player).Current;

        for (int t = 0; t < 240; t++)
        {
            arena.StepTick();
            WaterDepthTier under = arena.Map.Water.GetWaterTierAt(arena.Position(crab));
            habitat.Contains(under).Should().BeTrue($"shore_crab left its habitat for {under} at tick {t}");
            if (arena.World.Entities.GetHealth(player).Current < full)
            {
                break;
            }
        }

        arena.World.Entities.GetHealth(player).Current.Should().BeLessThan(full, "shore_crab should attack a player standing right at the shoreline edge");
    }

    private static List<MonsterSpawnedEvent> RunSpawner(ISpawnSurface surface, out MonsterCatalog catalog)
    {
        catalog = CreatureTestData.LoadCatalog();
        WorldSimulation world = new(tickRate: 30);
        MonsterSpawnerSystem spawner = new(catalog, CreatureTestData.LoadSpawning(), surface, Vector2.Zero, TestGameplayKeys.Entropy(3UL));
        world.RegisterSystem(spawner);
        Entity anchor = world.SpawnEntity(s_farSea, radius: 6f);
        world.Entities.SetComponent(anchor, default(SpawnAnchorComponent));

        List<MonsterSpawnedEvent> spawns = [];
        for (int i = 0; i < 2000; i++)
        {
            _ = world.Update(1.0 / 30.0);
            foreach (MonsterSpawnedEvent e in world.Events.Read<MonsterSpawnedEvent>())
            {
                spawns.Add(e);
            }
        }

        return spawns;
    }

    private static Entity Spawn(WorldSimulation world, MonsterCatalog catalog, string id, Vector2 position)
    {
        SpawningConfig config = CreatureTestData.LoadSpawning();
        ushort index = catalog.GetIndex(id);
        ScaledMonsterStats stats = new MonsterScaling(config).Compute(0f, isNight: false, catalog.GetDefinition(index));
        return MonsterFactory.Spawn(world, catalog, new MonsterBirth(index, position, stats, config.MonsterLayer, config.TargetLayerMask));
    }

    private static Vector2 Centre(int tx) => new((tx + 0.5f) * Tile, (Row + 0.5f) * Tile);

    /// <summary>Open water of one tier everywhere.</summary>
    private sealed class FixedWaterSurface(WaterDepthTier tier) : ISpawnSurface
    {
        public bool TrySampleSpawnBiome(Vector2 worldPosition, out BiomeKind biome)
        {
            biome = WaterDepth.BiomeFor(tier);
            return false;
        }

        public bool TrySampleSpawnWater(Vector2 worldPosition, out WaterDepthTier sampled)
        {
            sampled = tier;
            return true;
        }
    }
}
