// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Economy.Tower;
using Carbon.Items.Tower;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>A tower without a top: every floor is told by one type (ADR-225 D1 to D5).</summary>
public sealed class TowerTableTests
{
    private static readonly TowerTable s_tower = TowerTable.LoadFromJson(ShippedConfig.Read(TowerTable.FileName), ShippedConfig.Items);

    [Fact]
    public void Level_RisesExactlyOneAFloor_FromFive()
    {
        TowerRules.LevelOf(1).Should().Be(5);
        for (int floor = 2; floor < ushort.MaxValue - TowerRules.LevelOffset; floor++)
        {
            (TowerRules.LevelOf(floor) - TowerRules.LevelOf(floor - 1)).Should().Be(1);
        }
    }

    [Fact]
    public void HealthAndDamage_NeverFall_AndStayFinite_UpToTheLastNamedFloor()
    {
        float before = 0f;
        int level = 0;
        for (int floor = 1; floor <= TowerRules.HighestNamedFloor; floor++)
        {
            float growth = s_tower.GrowthOf(floor);
            int curve = s_tower.CurveLevelOf(floor);
            float.IsFinite(growth).Should().BeTrue();
            growth.Should().BeGreaterThanOrEqualTo(before);
            curve.Should().BeGreaterThanOrEqualTo(level).And.BeLessThanOrEqualTo(s_tower.TopLevel);
            (curve > level || growth > before || TowerRules.LevelOf(floor) == ushort.MaxValue).Should().BeTrue($"floor {floor} is no easier");
            before = growth;
            level = curve;
        }
    }

    [Fact]
    public void BandsComeRoundAfterTheLast_AndTheFloorsGoOn()
    {
        int round = s_tower.Bands.Count * TowerRules.ChestFloors;

        s_tower.BandOf(round).Should().BeSameAs(s_tower.Bands[^1]);
        s_tower.BandOf(round + 1).Should().BeSameAs(s_tower.Bands[0]);
        s_tower.HeightOf(TowerRules.HighestNamedFloor).Should().BeSameAs(s_tower.Heights[^1]);
    }

    [Fact]
    public void EveryTenthFloor_HoldsAGem_AndEveryFifthAChest()
    {
        Guid character = Guid.NewGuid();
        for (int floor = 1; floor <= 400; floor++)
        {
            TowerPay pay = Roll(character, floor);
            TowerHeight height = s_tower.HeightOf(floor);
            pay.Gold.Should().Be(height.Gold + (TowerRules.IsBossFloor(floor) ? height.ChestGold : 0L));
            (pay.Items.Count > 0).Should().Be(TowerRules.IsBossFloor(floor), $"floor {floor}");
            pay.Items.Count.Should().BeLessThanOrEqualTo(TowerTable.MostRewards);
            if (TowerRules.HasSureGem(floor))
            {
                pay.Items.Select(item => item.ItemId).Intersect(height.SureGems).Should().NotBeEmpty($"floor {floor} is a tenth floor");
            }
        }
    }

    [Fact]
    public void Roll_IsTheSameForTheSameCharacterAndFloor_UnderTheSameKey()
    {
        Guid character = Guid.NewGuid();

        Roll(character, 60).Items.Should().Equal(Roll(character, 60).Items);
        Enumerable.Range(1, 20).Select(_ => Describe(Roll(Guid.NewGuid(), 60))).Distinct().Should().HaveCountGreaterThan(1);
    }

    [Fact]
    public void HigherHeights_PayNoLessForSure()
    {
        IReadOnlyList<TowerHeight> heights = s_tower.Heights;
        for (int i = 1; i < heights.Count; i++)
        {
            heights[i].Gold.Should().BeGreaterThanOrEqualTo(heights[i - 1].Gold);
            heights[i].ChestGold.Should().BeGreaterThanOrEqualTo(heights[i - 1].ChestGold);
            heights[i].Picks.Should().BeGreaterThanOrEqualTo(heights[i - 1].Picks);
        }
    }

    [Theory]
    [InlineData(1, 0, true)]
    [InlineData(6, 4, false)]
    [InlineData(6, 5, true)]
    [InlineData(31, 30, true)]
    [InlineData(2, 30, false)]
    public void ARunStartsOnFloorOne_OrRightAfterAPassedFifthFloor(int floor, int passed, bool allowed) =>
        TowerRules.CanStartAt(floor, passed).Should().Be(allowed);

    private static string Describe(TowerPay pay) => string.Join(',', pay.Items.Select(item => $"{item.ItemId}x{item.Count}"));

    private static TowerPay Roll(Guid character, int floor)
    {
        DeterministicRandom random = TowerPayRoller.CreateRandom(TestGameplayKeys.Key(225UL), character, floor);
        return s_tower.Roll(floor, ref random);
    }
}
