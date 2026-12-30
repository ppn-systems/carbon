// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System;
using System.Numerics;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Systems;
using Carbon.Maps.Biomes;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Creatures.Spawning.Config;

namespace Carbon.Creatures.Tests;

public sealed class BloodMoonSpawningTests
{
    [Fact]
    public void MonsterScaling_BloodMoon_IsStrongerAndFasterThanRegularNight()
    {
        SpawningConfig config = CreatureTestData.LoadSpawning();
        MonsterScaling scaling = new(config);
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        MonsterDefinition orc = catalog.GetDefinition(catalog.GetIndex("rock_golem"));

        ScaledMonsterStats normalNight = scaling.Compute(5_000f, isNight: true, orc, isBloodMoon: false);
        ScaledMonsterStats bloodNight = scaling.Compute(5_000f, isNight: true, orc, isBloodMoon: true);

        bloodNight.MaxHealth.Should().BeGreaterThan(normalNight.MaxHealth);
        bloodNight.Damage.Should().BeGreaterThan(normalNight.Damage);
        bloodNight.Armor.Should().BeGreaterThan(normalNight.Armor);
        bloodNight.MoveSpeed.Should().BeGreaterThan(normalNight.MoveSpeed);
    }

    [Fact]
    public void Spawner_BloodMoon_RaisesBudgetOverNormalNight()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        SpawningConfig config = CreatureTestData.LoadSpawning();
        MonsterSpawnerSystem spawner = new(catalog, config, new FixedBiomeSampler(BiomeKind.LushPlains), Vector2.Zero, TestGameplayKeys.Entropy(9UL))
        {
            TimeOfDayHours = 22f,
            IsBloodMoon = false,
        };

        int normalNightBudget = spawner.GetBudget();
        spawner.IsBloodMoon = true;
        int bloodMoonBudget = spawner.GetBudget();

        bloodMoonBudget.Should().BeGreaterThan(normalNightBudget);
    }

    [Fact]
    public void SpawningConfig_InvalidBloodMoonValues_AreRefused()
    {
        SpawningConfig config = CreatureTestData.LoadSpawning();
        config = config with { BloodMoon = config.BloodMoon with { StatMultiplier = 0.5f } };

        Action act = () => _ = SpawningCompiler.Judge(config);
        act.Should().Throw<InvalidDataException>();
    }
}
