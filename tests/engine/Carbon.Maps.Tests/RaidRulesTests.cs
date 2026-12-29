// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Placement;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The rules of a raid (ADR-096), without a world.</summary>
public sealed class RaidRulesTests
{
    private const ushort Rate = 30;

    private static readonly DefenceRules s_rules = DefenceRules.Default;

    [Fact]
    public void Clock_JudgesOncePerSecond()
    {
        RaidClock clock = new(s_rules);
        for (int tick = 1; tick < Rate; tick++)
        {
            clock.Tick(postStands: true, Rate).Should().Be(RaidVerdict.Waiting);
        }

        clock.Tick(postStands: true, Rate).Should().Be(RaidVerdict.SecondPassed);
        clock.Tick(postStands: true, Rate).Should().Be(RaidVerdict.Waiting);
    }

    [Fact]
    public void FallenPost_EndsTheRaidOnAnyTick()
    {
        RaidClock clock = new(s_rules);

        clock.Tick(postStands: false, Rate).Should().Be(RaidVerdict.PostFallen);
    }

    [Fact]
    public void LivingWave_IsFollowedOnlyWhenItsTimeIsUp()
    {
        RaidClock clock = new(s_rules);
        for (int second = 1; second < s_rules.WaveSeconds; second++)
        {
            clock.Second(defended: true, monstersLeft: 1).Should().Be(RaidVerdict.Fighting);
        }

        clock.SecondsLeft.Should().Be(1);
        clock.Second(defended: true, monstersLeft: 1).Should().Be(RaidVerdict.NextWave);
        clock.Wave.Should().Be(1);
        clock.SecondsLeft.Should().Be(s_rules.WaveSeconds);
        clock.WaveSize.Should().Be(s_rules.WaveSizes[1]);
    }

    [Fact]
    public void SlainWave_IsFollowedAtOnce()
    {
        RaidClock clock = new(s_rules);

        clock.Second(defended: true, monstersLeft: 0).Should().Be(RaidVerdict.NextWave);
        clock.Wave.Should().Be(1);
    }

    [Fact]
    public void LastWaveOver_WinsTheRaid()
    {
        RaidClock clock = new(s_rules);
        for (int wave = 1; wave < s_rules.WaveSizes.Count; wave++)
        {
            clock.IsLastWave.Should().BeFalse();
            clock.Second(defended: true, monstersLeft: 0).Should().Be(RaidVerdict.NextWave);
        }

        clock.IsLastWave.Should().BeTrue();
        clock.Second(defended: true, monstersLeft: 0).Should().Be(RaidVerdict.Won);
        clock.Wave.Should().Be(s_rules.WaveSizes.Count - 1);
    }

    [Fact]
    public void Absence_EndsTheRaidAfterTheGrace_AndADefenderStartsItAnew()
    {
        RaidClock clock = new(s_rules);
        for (int second = 1; second < s_rules.PresenceGraceSeconds; second++)
        {
            clock.Second(defended: false, monstersLeft: 1).Should().Be(RaidVerdict.Fighting);
        }

        clock.Second(defended: true, monstersLeft: 1).Should().Be(RaidVerdict.Fighting);
        for (int second = 1; second < s_rules.PresenceGraceSeconds; second++)
        {
            clock.Second(defended: false, monstersLeft: 1).Should().Be(RaidVerdict.Fighting);
        }

        clock.Second(defended: false, monstersLeft: 1).Should().Be(RaidVerdict.Abandoned);
    }

    [Fact]
    public void Mark_RunsThenRests()
    {
        Guid blower = Guid.NewGuid();
        DefenceMark running = DefenceMark.Running(7UL, blower);
        DefenceMark cooling = DefenceMark.Cooling(7UL, blower, 100UL);

        running.Should().Be(new DefenceMark(7UL, blower, IsActive: true, IsHornOwed: false, 0UL));
        running.IsCoolingAt(0UL).Should().BeFalse();
        cooling.IsActive.Should().BeFalse();
        cooling.IsCoolingAt(99UL).Should().BeTrue();
        cooling.IsCoolingAt(100UL).Should().BeFalse();
        cooling.AfterRestart().Should().Be(cooling);
    }

    [Fact]
    public void Mark_OfARaidCutByARestart_OwesTheHornUntilItIsReturned()
    {
        DefenceMark owed = DefenceMark.Running(7UL, Guid.NewGuid()).AfterRestart();

        owed.IsActive.Should().BeFalse();
        owed.IsHornOwed.Should().BeTrue();
        owed.IsCoolingAt(0UL).Should().BeFalse();
        owed.AfterRestart().Should().Be(owed);
        owed.HornReturned().IsHornOwed.Should().BeFalse();
    }

    [Theory]
    [InlineData(20, true, true, true)]
    [InlineData(21, false, true, true)]
    [InlineData(40, false, true, true)]
    [InlineData(41, false, false, false)]
    public void Nearness_HasThePlotAndTheTwoPlotAndThePresenceRadius(int distance, bool inPlot, bool overlap, bool present)
    {
        DefencePlots.InPlot(s_rules, 0, 0, distance, -distance).Should().Be(inPlot);
        DefencePlots.Overlap(s_rules, 0, 0, -distance, 0).Should().Be(overlap);
        DefencePlots.IsPresent(s_rules, 0, 0, 0, distance).Should().Be(present);
        DefencePlots.IsBeside(0, 0, 1, -1).Should().BeTrue();
        DefencePlots.IsBeside(0, 0, 2, 0).Should().BeFalse();
    }

    [Fact]
    public void Plots_AreSharedOnlyByMutualGrant()
    {
        BuildPermissionTable permissions = new();
        DefencePlots.AreLinked(permissions, 1UL, 1UL).Should().BeTrue();
        permissions.Grant(1UL, 2UL);
        DefencePlots.AreLinked(permissions, 1UL, 2UL).Should().BeFalse();
        permissions.Grant(2UL, 1UL);
        DefencePlots.AreLinked(permissions, 1UL, 2UL).Should().BeTrue();
    }

    [Fact]
    public void Posts_AreSearchedRingByRingAndRowByRow()
    {
        List<(int, int)> asked = [];

        bool found = PostSearch.TryFind(1, 10, 20, (x, y) =>
        {
            asked.Add((x, y));
            return false;
        }, out int postX, out int postY);

        found.Should().BeFalse();
        (postX, postY).Should().Be((10, 20));
        asked.Should().Equal((10, 20), (9, 19), (10, 19), (11, 19), (9, 20), (11, 20), (9, 21), (10, 21), (11, 21));
    }

    [Theory]
    [InlineData(StructureKind.WoodChest, true, true)]
    [InlineData(StructureKind.CryptChest, true, true)]
    [InlineData(StructureKind.SpikeTrap, false, false)]
    [InlineData(StructureKind.GuardPost, false, false)]
    [InlineData(StructureKind.WoodWall, false, true)]
    public void Siege_SparesChests_AndNeverRebuildsTrapsAndPosts(StructureKind kind, bool neverBreaks, bool rebuilt)
    {
        SiegeRules.NeverBreaks(kind).Should().Be(neverBreaks);
        SiegeRules.IsRebuilt(kind).Should().Be(rebuilt);
    }

    [Theory]
    [InlineData(0f, 10f)]
    [InlineData(9.5f, 10f)]
    [InlineData(25f, 25f)]
    public void Siege_ABlowOnAStructure_DoesTheAttackAndNoLessThanTen(float attack, float damage) =>
        SiegeRules.StructureDamage(attack).Should().Be(damage);

    [Fact]
    public void Wave_DrawsEveryMonsterButTheElite()
    {
        RaidClock clock = new(s_rules);
        WaveRoster.IsElite(clock, clock.WaveSize - 1).Should().BeFalse();
        while (!clock.IsLastWave)
        {
            _ = clock.Second(defended: true, monstersLeft: 0);
        }

        WaveRoster.IsElite(clock, clock.WaveSize - 1).Should().BeTrue();
        DeterministicRandom random = new(5UL);
        DeterministicRandom untouched = new(5UL);
        WaveRoster.Pick(s_rules, isElite: true, ref random).Should().Be(s_rules.EliteMonster);
        random.NextFloat().Should().Be(untouched.NextFloat());
        s_rules.Monsters.Should().Contain(WaveRoster.Pick(s_rules, isElite: false, ref random));
    }

    [Fact]
    public void Ring_DrawsUntilATileIsOpen_AndTakesTheLastOfThirtyTwo()
    {
        DeterministicRandom random = new(9UL);
        int drawn = 0;

        (int x, int y) = SpawnRing.Pick(s_rules, 100, 200, ref random, (_, _) => ++drawn == 3);

        drawn.Should().Be(3);
        Math.Sqrt(((x - 100) * (x - 100)) + ((y - 200) * (y - 200))).Should().BeInRange(s_rules.SpawnMinTiles - 1, s_rules.SpawnMaxTiles + 1);
        drawn = 0;
        _ = SpawnRing.Pick(s_rules, 100, 200, ref random, (_, _) =>
        {
            drawn++;
            return false;
        });
        drawn.Should().Be(32);
    }
}
