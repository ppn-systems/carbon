// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning.Config;
using Carbon.Maps.Biomes;
using FluentAssertions;
using Xunit;

namespace Carbon.Creatures.Tests;

/// <summary>ADR-227 D10: two species live in each region of the underworld, and nowhere else.</summary>
public sealed class UnderworldSpawningTests
{
    private static readonly MonsterCatalog s_catalog = CreatureTestData.LoadCatalog();

    [Theory]
    [InlineData(BiomeKind.GlowcapForest, "glowcap_brute", "spore_drifter")]
    [InlineData(BiomeKind.SunlessShore, "gloom_snapper", "pale_wader")]
    [InlineData(BiomeKind.CrystalForest, "shard_stag", "prism_weaver")]
    public void Update_InARegion_BringsItsTwoSpeciesAlone(BiomeKind region, string first, string second)
    {
        SpawnRun run = new(config: CreatureTestData.LoadSpawning().ForUnderworld(), surface: new FixedBiomeSampler(region));
        _ = run.AddPlayer(Vector2.Zero);

        run.Step(3_000);

        string[] met = [.. run.Spawns.Select(s => s_catalog.GetDefinition(s.MonsterIndex).Id).Distinct(StringComparer.Ordinal)];
        met.Should().BeEquivalentTo([first, second]);
    }

    [Fact]
    public void Update_InTheSeaOfFire_BringsTheHoundOnDryGround_AndTheLakeKeepsTheTortoise()
    {
        SpawningConfig below = CreatureTestData.LoadSpawning().ForUnderworld();
        SpawnRun run = new(config: below, surface: new FixedBiomeSampler(BiomeKind.SeaOfFire));
        _ = run.AddPlayer(Vector2.Zero);

        run.Step(3_000);

        run.Spawns.Select(s => s_catalog.GetDefinition(s.MonsterIndex).Id).Distinct(StringComparer.Ordinal).Should().Equal("kiln_hound");
        below.LavaLake!.Entries.Select(e => e.Monster).Should().Equal("magma_tortoise");
    }

    [Fact]
    public void SpawnTables_OfTheSurfaceAndTheMines_NeverListAnUnderworldSpecies()
    {
        SpawningConfig config = CreatureTestData.LoadSpawning();
        HashSet<string> deep =
        [
            .. config.SpawnTables.Where(t => BiomeLand.IsDeep(t.Biome)).SelectMany(t => t.Entries).Select(e => e.Monster),
            .. config.Underworld!.Lake!.Entries.Select(e => e.Monster),
        ];

        deep.Should().HaveCount(8);
        config.SpawnTables.Where(t => !BiomeLand.IsDeep(t.Biome)).SelectMany(t => t.Entries).Select(e => e.Monster)
            .Should().NotContain(m => deep.Contains(m));
    }

    [Fact]
    public void Construction_WithOneWhoLiesUnderTheLavaInALandTable_IsRefused()
    {
        SpawningConfig below = CreatureTestData.LoadSpawning().ForUnderworld();
        SpawnTable sea = below.SpawnTables.Single(t => t.Biome == BiomeKind.SeaOfFire);
        below = below with
        {
            SpawnTables = [sea with { Entries = [.. sea.Entries, new SpawnTableEntry { Monster = "magma_tortoise", Weight = 1f }] }],
        };

        Action build = () => _ = new SpawnRun(config: below, surface: new FixedBiomeSampler(BiomeKind.SeaOfFire));

        build.Should().Throw<ArgumentException>().WithMessage("*magma_tortoise*only under the lava*");
    }

    [Fact]
    public void ForUnderworld_HasNoWaterTable_SoTheLakesHoldNothingOfTheSea()
    {
        CreatureTestData.LoadSpawning().WaterSpawnTables.Should().NotBeEmpty();

        CreatureTestData.LoadSpawning().ForUnderworld().WaterSpawnTables.Should().BeEmpty();
    }
}
