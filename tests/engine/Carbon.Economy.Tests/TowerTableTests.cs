// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Carbon.Economy.Bags;
using Carbon.Economy.Tower;
using Carbon.Items.Definitions;
using Carbon.Items.Sockets;
using Carbon.Items.Tower;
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

    [Fact]
    public void HigherHeights_BringABagThatDrawsNoFewerThingsAndIsWorthNoLess()
    {
        ItemBagTable bags = ItemBagTable.LoadFromJson(ShippedConfig.Read(ItemBagTable.FileName), ShippedConfig.Items);
        GemCatalog gems = GemCatalog.LoadFromJson(ShippedConfig.Read("gems.json"), ShippedConfig.Items);
        foreach (Func<TowerHeight, uint> which in new Func<TowerHeight, uint>[] { h => h.Bag, h => h.GemBag })
        {
            int picks = 0;
            double worth = 0d;
            foreach (TowerHeight height in s_tower.Heights)
            {
                bags.TryGet(which(height), out ItemBag? bag).Should().BeTrue();
                double mean = MeanWorth(bag!, gems);
                bag!.Picks.Should().BeGreaterThanOrEqualTo(picks, $"from floor {height.FromFloor}");
                mean.Should().BeGreaterThanOrEqualTo(worth, $"from floor {height.FromFloor}");
                (picks, worth) = (bag.Picks, mean);
            }
        }
    }

    // A thing is worth its base price, a gem the rough gems it takes to cut and combine one, and anything else nothing.
    private static double MeanWorth(ItemBag bag, GemCatalog gems)
    {
        double rough = ShippedConfig.Items.TryGet(gems.RoughGemItemId, out ItemCatalogEntry? stone) ? stone.BasePrice : 0L;
        double Worth(uint item)
        {
            ShippedConfig.Items.TryGet(item, out ItemCatalogEntry? entry).Should().BeTrue();
            return gems.GemOf(item).IsValid
                ? rough / gems.CutCount * Math.Pow(gems.CombineCount, int.Parse(entry!.Code[(entry.Code.LastIndexOf('_') + 1)..], CultureInfo.InvariantCulture) - 1)
                : entry!.BasePrice;
        }

        return bag.Picks * bag.Contents.Sum(line => line.Weight * line.Items.Average(Worth) * (line.Min + line.Max) / 2d) /
            bag.Contents.Sum(static line => line.Weight);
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
