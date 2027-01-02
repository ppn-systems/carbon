// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Economy.Tower;
using Carbon.Items.Tower;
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
    public void AFifthFloorPaysOneBag_ATenthItsGemBagBesides_AndTheFloorsBetweenNone()
    {
        for (int floor = 1; floor <= 400; floor++)
        {
            TowerPay pay = s_tower.PayOf(floor);
            TowerHeight height = s_tower.HeightOf(floor);
            pay.Gold.Should().Be(height.Gold + (TowerRules.IsBossFloor(floor) ? height.ChestGold : 0L));
            TowerReward[] bags = (TowerRules.IsBossFloor(floor), TowerRules.HasSureGem(floor)) switch
            {
                (false, _) => [],
                (true, false) => [new TowerReward(height.Bag, 1)],
                _ => [new TowerReward(height.Bag, 1), new TowerReward(height.GemBag, 1)],
            };
            pay.Items.Should().Equal(bags, $"floor {floor}");
        }
    }

    [Fact]
    public void HigherHeights_PayNoLessForSure()
    {
        IReadOnlyList<TowerHeight> heights = s_tower.Heights;
        for (int i = 1; i < heights.Count; i++)
        {
            heights[i].Gold.Should().BeGreaterThanOrEqualTo(heights[i - 1].Gold);
            heights[i].ChestGold.Should().BeGreaterThanOrEqualTo(heights[i - 1].ChestGold);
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
}
