// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Economy.WorldBoss;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>The pure rules of the world boss and the worth of its reward (ADR-102).</summary>
public sealed class WorldBossRulesTests
{
    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(Path.Combine(AppContext.BaseDirectory, "config"));

    [Fact]
    public void PickSpecies_NeverRepeatsTheTurnBefore_AndUsesEveryOne()
    {
        GameplayKey key = GameplayKey.FromBytes([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16]);
        HashSet<int> seen = [];
        int before = WorldBossRules.PickSpecies(key, 0L, 8);
        for (long turn = 1; turn < 20_000; turn++)
        {
            int pick = WorldBossRules.PickSpecies(key, turn, 8);
            pick.Should().BeInRange(0, 7).And.NotBe(before, "turn {0}", turn);
            _ = seen.Add(pick);
            before = pick;
        }

        seen.Should().HaveCount(8);
    }

    [Fact]
    public void PickCalled_IsNeverTheSpeciesBefore_AndUsesEveryOne()
    {
        GameplayKey key = GameplayKey.FromBytes([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16]);
        HashSet<int> seen = [];
        int before = -1;
        for (long appear = 1; appear < 5_000; appear++)
        {
            int pick = WorldBossRules.PickCalled(key, appear, before, 8);
            pick.Should().BeInRange(0, 7).And.NotBe(before, "second {0}", appear);
            _ = seen.Add(pick);
            before = pick;
        }

        seen.Should().HaveCount(8);
    }

    [Theory]
    [InlineData(2, 2, 3)]
    [InlineData(7, 7, 0)]
    [InlineData(2, 5, 2)]
    public void AfterPrevious_PassesOverTheSpeciesJustCalled(int pick, int previous, int expected) =>
        WorldBossRules.AfterPrevious(pick, previous, 8).Should().Be(expected);

    [Theory]
    [InlineData(601, false)]
    [InlineData(600, true)]
    [InlineData(1, true)]
    public void ScheduledSoon_IsTheHoldBackBeforeATurn(int secondsAhead, bool soon)
    {
        WorldBossDocument settings = s_economy.WorldBoss!.Settings;

        WorldBossRules.IsScheduledSoon(settings, (5L * settings.PeriodSeconds) - secondsAhead).Should().Be(soon);
    }

    // The clearance is a circle: the tile on its edge may be built on, the one inside it may not (ADR-102 D7).
    [Fact]
    public void Clearance_IsACircleWithoutItsEdge()
    {
        WorldBossDocument settings = s_economy.WorldBoss!.Settings;
        int radius = settings.StructureClearanceTiles;

        WorldBossRules.IsInClearance(settings, 0, 0).Should().BeTrue();
        WorldBossRules.IsInClearance(settings, radius - 1, 0).Should().BeTrue();
        WorldBossRules.IsInClearance(settings, radius, 0).Should().BeFalse();
        WorldBossRules.IsInClearance(settings, 0, -radius).Should().BeFalse();

        // A corner of the square around the circle is outside it.
        WorldBossRules.IsInClearance(settings, radius - 1, radius - 1).Should().BeFalse();
    }

    [Theory]
    [InlineData(new int[0], 10)]
    [InlineData(new[] { 1, 2, 3 }, 10)]
    [InlineData(new[] { 90, 20, 40 }, 40)]
    [InlineData(new[] { 20, 30, 40, 50 }, 35)]
    [InlineData(new[] { 150, 160 }, 100)]
    public void Level_IsTheMedianStage_InsideTheRange(int[] stages, int expected) =>
        WorldBossRules.Level(stages, 10, 100).Should().Be(expected);

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(40)]
    [InlineData(100)]
    public void Reward_NeverHoldsMoreGoldThanTheMostAskedFor(int stage)
    {
        WorldBossTable table = s_economy.WorldBoss!;
        double budget = s_economy.HunterIncome.GoldPerHour(stage, stage) * 0.25d;
        for (ulong seed = 0UL; seed < 5_000UL; seed++)
        {
            DeterministicRandom random = new(seed);
            WorldBossReward reward = table.Roll(table.Settings.Species[(int)(seed % (ulong)table.Settings.Species.Count)].Monster, stage, budget, s_economy.Prices, ref random);
            reward.Gold.Should().BeLessThanOrEqualTo(WorldBossTable.MostGold(budget));
        }
    }

    [Theory]
    [InlineData(10)]
    [InlineData(40)]
    [InlineData(100)]
    public void Reward_IsWorthFifteenMinutesOfHunting(int stage)
    {
        WorldBossTable table = s_economy.WorldBoss!;
        double hunting = s_economy.HunterIncome.GoldPerHour(stage, stage) * 0.25d;
        DeterministicRandom random = new(7UL);
        double total = 0d;
        const int Rolls = 20_000;
        for (int i = 0; i < Rolls; i++)
        {
            WorldBossReward reward = table.Roll(table.Settings.Species[i % table.Settings.Species.Count].Monster, stage, hunting, s_economy.Prices, ref random);
            total += reward.Gold;
            total += reward.MaterialCount == 0 ? 0L : s_economy.Prices.GetSellPrice(reward.MaterialId) * reward.MaterialCount;
            total += reward.BossMaterialId == 0U ? 0L : s_economy.Prices.GetSellPrice(reward.BossMaterialId);
            total += reward.SignatureId == 0U ? 0L : s_economy.Prices.GetSellPrice(reward.SignatureId);
        }

        hunting.Should().BePositive();
        (total / Rolls).Should().BeApproximately(hunting, hunting * 0.15d);
    }
}
