// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Spawning.Config;
using FluentAssertions;
using Xunit;

namespace Carbon.Creatures.Tests;

/// <summary>How strong the land under the mines is, beside the surface over it (ADR-227 D9).</summary>
public sealed class UnderworldScalingTests
{
    private readonly SpawningConfig _surface = CreatureTestData.LoadSpawning();

    [Theory]
    [InlineData(0f)]
    [InlineData(6_400f)]
    [InlineData(40_000f)]
    [InlineData(120_000f)]
    public void LevelAt_TheSameTileBelow_IsTheOffsetAboveTheSurface(float distance)
    {
        int above = new MonsterScaling(_surface).LevelAt(distance, out _);
        int below = new MonsterScaling(_surface.ForUnderworld()).LevelAt(distance, out _);

        _surface.Underworld!.LevelOffset.Should().Be(10, "the owner asked for ten levels");
        below.Should().Be(above + _surface.Underworld.LevelOffset);
    }

    [Fact]
    public void Compute_Below_GivesTheNumbersOfTheRaisedLevel()
    {
        MonsterDefinition golem = CreatureTestData.LoadCatalog().GetDefinition(CreatureTestData.LoadCatalog().GetIndex("rock_golem"));
        MonsterScaling above = new(_surface);
        MonsterScaling below = new(_surface.ForUnderworld());

        ScaledMonsterStats deep = below.Compute(40_000f, isNight: false, golem);
        int level = above.LevelAt(40_000f, out int band) + 10;

        deep.Should().Be(above.ComputeAtLevel(level, band, isNight: false, golem));
    }

    [Fact]
    public void Compute_Below_KnowsNeitherNightNorBloodMoon()
    {
        MonsterDefinition golem = CreatureTestData.LoadCatalog().GetDefinition(CreatureTestData.LoadCatalog().GetIndex("rock_golem"));
        SpawningConfig config = _surface.ForUnderworld();
        MonsterScaling below = new(config);

        ScaledMonsterStats day = below.Compute(40_000f, isNight: false, golem);
        ScaledMonsterStats moon = below.Compute(40_000f, isNight: true, golem, isBloodMoon: true);

        moon.Should().Be(day with { IsNight = true });
        config.HasBloodMoon.Should().BeFalse();
        config.BloodMoon.BonusLootRolls.Should().Be(0);
        config.BloodMoon.AggroMultiplierBonus.Should().Be(1f);
    }

    [Fact]
    public void ForUnderworld_TakesItsOwnBlock()
    {
        UnderworldSpawningConfig block = _surface.Underworld!;
        SpawningConfig below = _surface.ForUnderworld();

        below.Dungeon!.ExitSafeMarginTiles.Should().Be(block.ExitSafeMarginTiles);
        below.PackSpawnChance.Should().Be(block.PackSpawnChance);
        below.RefillPerMinute.Should().Be(block.RefillPerMinute);
        below.MaxPackExtra.Should().Be(block.MaxPackExtra);
        below.ExperienceMultiplier.Should().Be(block.ExperienceMultiplier);
        _surface.ExperienceMultiplier.Should().Be(1f);
    }
}
