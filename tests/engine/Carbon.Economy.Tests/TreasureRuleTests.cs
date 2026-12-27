// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Presence;
using Carbon.Economy.Treasure;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>What the numbers of <c>treasure.json</c> mean: the answer of a dig, the circle and the chances of a map.</summary>
public sealed class TreasureRuleTests
{
    private static readonly TreasureTable s_table = TreasureTable.LoadFromJson(ShippedConfig.Read("treasure.json"), ShippedConfig.Items);

    [Theory]
    [InlineData(0f, DigFinding.Found)]
    [InlineData(1.5f, DigFinding.Found)]
    [InlineData(1.51f, DigFinding.VeryNear)]
    [InlineData(8f, DigFinding.VeryNear)]
    [InlineData(8.01f, DigFinding.Near)]
    [InlineData(18f, DigFinding.Near)]
    [InlineData(18.01f, DigFinding.Far)]
    public void JudgeDig_AtEachRadius_TakesTheCloserAnswer(float tiles, DigFinding finding) =>
        s_table.JudgeDig(tiles).Should().Be(finding);

    [Fact]
    public void RollCircleCentre_AnyRoll_KeepsTheTreasureInsideTheRim()
    {
        DeterministicRandom random = new(7UL);
        for (int i = 0; i < 4_000; i++)
        {
            (int x, int y) = s_table.RollCircleCentre(100, -50, ref random);

            Math.Sqrt(Math.Pow(x - 100, 2) + Math.Pow(y + 50, 2)).Should().BeLessThan(s_table.Settings.CircleRadiusTiles - 1);
        }
    }

    [Theory]
    [InlineData(MonsterRank.Normal, false)]
    [InlineData(MonsterRank.Elite, true)]
    [InlineData(MonsterRank.Boss, true)]
    public void CanCarryMap_OfARank_IsThatOfAnEliteOrBetter(MonsterRank rank, bool carries) =>
        TreasureTable.CanCarryMap(rank).Should().Be(carries);

    [Fact]
    public void Rolls_OfEachSource_AreUnderThatSourcesChance()
    {
        AssertChance(s_table.Settings.EliteMapChance, (ref r) => s_table.RollKillMap(MonsterRank.Elite, ref r));
        AssertChance(s_table.Settings.BossMapChance, (ref r) => s_table.RollKillMap(MonsterRank.Boss, ref r));
        AssertChance(s_table.Settings.FishingMapChance, s_table.RollFishingMap);
        AssertChance(s_table.Settings.CryptChestMapChance, s_table.RollCryptChestMap);
    }

    private delegate bool Source(ref DeterministicRandom random);

    // One draw each, so a source never moves the draws behind it.
    private static void AssertChance(float chance, Source source)
    {
        for (ulong seed = 0; seed < 20_000; seed++)
        {
            DeterministicRandom rolled = new(seed);
            DeterministicRandom expected = new(seed);
            bool under = expected.NextFloat() < chance;

            source(ref rolled).Should().Be(under);
            rolled.NextULong().Should().Be(expected.NextULong());
        }
    }
}
