// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Spawning.Config;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using FluentAssertions;
using FluentAssertions.Execution;
using Xunit;

namespace Carbon.Creatures.Tests;

/// <summary>
/// The world is alive at every distance from the origin: every place has a species at every level (ADR-080), and a species
/// names exactly the lands that hold it.
/// </summary>
public sealed class FarLandsTests
{
    private const int FewSpeciesLevel = 36;

    private const int FewestSpecies = 3;

    // Deep water is not for newcomers (issue #564): the lowest species of these two tiers live there from these levels on.
    private const int DeepWaterFirstLevel = 10;

    private const int AbyssFirstLevel = 25;

    private static readonly MonsterCatalog s_catalog = CreatureTestData.LoadCatalog();

    private static readonly SpawningConfig s_config = CreatureTestData.LoadSpawning();

    private static readonly float[] s_rolls = [0f, 0.5f, 0.999f];

    private static IEnumerable<int> Levels => Enumerable.Range(1, 100).Concat([101, 150, 1000, s_config.Level.MaxLevel]);

    [Fact]
    public void TryPick_EveryTableAtEveryLevelAndHour_FindsASpecies()
    {
        SpeciesSpawnTables species = new(s_catalog, s_config);
        List<(string Name, SpeciesSpawnTables.Table Table)> tables =
        [
            .. s_config.SpawnTables.Select(t => (t.Biome.ToString(), species.Land(t.Biome)!)),
            .. s_config.WaterSpawnTables.Select(t => (t.Tier.ToString(), species.Water(t.Tier)!)),
        ];
        using AssertionScope scope = new();

        foreach ((string name, SpeciesSpawnTables.Table table) in tables)
        {
            foreach ((string hour, bool isNight, bool isBloodMoon) in new[] { ("day", false, false), ("night", true, false), ("blood moon", true, true) })
            {
                int[] empty = [.. Levels.Where(level => level >= LowestLevel(name) && !s_rolls.All(roll => table.TryPick(roll, isNight, isBloodMoon, level, out _, out _)))];
                empty.Should().BeEmpty($"{name} has to hold a species by {hour} at every level");
            }
        }
    }

    [Fact]
    public void LandTables_FromTheSecondHalfOfTheClimb_OfferAtLeastThreeSpecies()
    {
        using AssertionScope scope = new();

        foreach (SpawnTable table in s_config.SpawnTables.Where(t => !BiomeLand.IsDeep(t.Biome)))
        {
            int[] few =
            [
                .. Levels.Where(level => level >= FewSpeciesLevel &&
                    table.Entries.Count(e => e.Weight > 0f && Definition(e.Monster).IsSpawnableAt(level)) < FewestSpecies),
            ];
            few.Should().BeEmpty($"{table.Biome} has to offer {FewestSpecies} species from level {FewSpeciesLevel} on");
        }
    }

    [Theory]
    [InlineData(MonsterDefinition.OpenEndedLevel - 1, false)]
    [InlineData(MonsterDefinition.OpenEndedLevel, true)]
    public void IsSpawnableAt_FarAboveTheMaximum_HoldsOnlyForASpeciesWithoutACap(int maxLevel, bool goesOn)
    {
        MonsterDefinition def = new() { MaxLevel = maxLevel };

        def.HasLevelCap.Should().Be(!goesOn);
        def.IsSpawnableAt(s_config.Level.MaxLevel).Should().Be(goesOn);
        def.ReachesLevel(maxLevel).Should().BeTrue();
    }

    [Fact]
    public void PreferredBiomes_OfEveryCommonSpecies_AreTheLandsWhoseTableListsIt()
    {
        using AssertionScope scope = new();

        foreach (MonsterDefinition def in s_catalog.Definitions.ToArray().Where(d => !d.IsBoss && !d.IsElite && d.Habitat is null))
        {
            // A lake of lava lies in the Sea of Fire only.
            IEnumerable<BiomeKind> lake = s_config.Underworld!.Lake!.Entries.Any(e => e.Monster == def.Id) ? [BiomeKind.SeaOfFire] : [];
            BiomeKind[] listed = [.. s_config.SpawnTables.Where(t => t.Entries.Any(e => e.Monster == def.Id)).Select(t => t.Biome), .. lake];
            def.PreferredBiomes.Order().Should().Equal(listed.Order(), $"'{def.Id}' says where it lives");
        }
    }

    [Fact]
    public void PreferredBiomes_OfEveryEliteSpecies_AreThoseOfItsBaseSpecies()
    {
        MonsterDefinition[] all = s_catalog.Definitions.ToArray();
        using AssertionScope scope = new();

        foreach (MonsterDefinition elite in all.Where(d => d.IsElite))
        {
            MonsterDefinition baseDef = all.Single(d => d.EliteVariant == elite.Id);
            elite.PreferredBiomes.Order().Should().Equal(baseDef.PreferredBiomes.Order(), $"'{elite.Id}' lives where '{baseDef.Id}' does");
        }
    }

    [Fact]
    public void TreasureGuardPick_AtLevel150_FindsASpeciesInEveryLand()
    {
        using AssertionScope scope = new();

        foreach (SpawnTable table in s_config.SpawnTables)
        {
            SpawnRun run = new(surface: new FixedBiomeSampler(table.Biome));
            Vector2 treasure = DistanceOfLevel(run, 150);

            run.Spawner.TryPickForGroup(treasure, 0.5f, out _, out _).Should().BeTrue($"{table.Biome} has to raise guards at level 150");
            run.Spawner.TryPickAnySpecies(treasure, 0.5f, out _, out _).Should().BeTrue("guards also rise where no ground is open");
        }
    }

    [Theory]
    [InlineData(45)]
    [InlineData(150)]
    public void Update_AroundAHeroOfAFarLevel_ProducesMonsters(int level)
    {
        SpawnRun run = new();
        Vector2 hero = DistanceOfLevel(run, level);
        _ = run.AddPlayer(hero);

        run.Step(30);

        run.CountWithin(hero, run.Config.SpawnRadius).Should().BePositive($"LushPlains is alive at level {level}");
    }

    private static int LowestLevel(string table) => table switch
    {
        nameof(WaterDepthTier.Deep) => DeepWaterFirstLevel,
        nameof(WaterDepthTier.Abyss) => AbyssFirstLevel,
        // The underworld is never below the surface's first level and its offset (ADR-227 D9).
        _ when Enum.TryParse(table, out BiomeKind biome) && BiomeLand.IsDeep(biome) => 1 + s_config.Underworld!.LevelOffset,
        _ => 1,
    };

    private static MonsterDefinition Definition(string id) => s_catalog.GetDefinition(s_catalog.GetIndex(id));

    // The nearest point east of the origin whose area level is the one asked for.
    private static Vector2 DistanceOfLevel(SpawnRun run, int level)
    {
        float near = 0f;
        float far = 10_000_000f;
        for (int i = 0; i < 64; i++)
        {
            float middle = (near + far) * 0.5f;
            if (run.Spawner.GetAreaLevel(new Vector2(middle, 0f)) < level)
            {
                near = middle;
            }
            else
            {
                far = middle;
            }
        }

        return new Vector2(far, 0f);
    }
}
