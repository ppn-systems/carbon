// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Carbon.Economy.Treasure;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>What the great rocks hold, as shipped (ADR-228 D3).</summary>
public sealed class GreatRockTableTests
{
    private static GreatRockTable Shipped() =>
        TreasureTable.LoadFromJson(ShippedConfig.Read("treasure.json"), ShippedConfig.Items).GreatRocks;

    [Fact]
    public void Bands_FollowTheOreBandsOfTheMines_EachAHundredInAll()
    {
        GreatRockTable rocks = Shipped();

        rocks.Bands.Select(band => band.MinTier).Should().Equal(MineCatalog.Shipped[MineKind.Stone].Bands.Select(band => band.MinTier));
        rocks.Bands.Select(band => band.TotalWeight).Should().AllBeEquivalentTo(100);
    }

    [Theory]
    [InlineData(0, 37, 5)]
    [InlineData(1, 32, 6)]
    [InlineData(3, 28, 8)]
    public void ABand_HoldsNothingAMonsterAndCrystalAndGem_InTheDecidedShares(int tier, int nothing, int monster)
    {
        Shipped().TryGetBand(tier, out GreatRockBand band).Should().BeTrue();

        band.Contents.Single(c => c.ItemId == 0U && !c.IsMonster).Weight.Should().Be(nothing);
        band.Contents.Single(c => c.IsMonster).Weight.Should().Be(monster);
        band.Contents.Should().Contain(c => c.ItemId == ShippedConfig.Items.ResolveId("mana_crystal"));
        band.Contents.Should().Contain(c => c.ItemId == ShippedConfig.Items.ResolveId("rough_gem"));
        band.Contents.Should().NotContain(c => c.ItemId == ShippedConfig.Items.ResolveId("starfall_ore"));
    }

    [Fact]
    public void EveryContentOfABand_IsDrawn_AboutAsOftenAsItsWeight()
    {
        const int Rocks = 20_000;
        foreach (GreatRockBand band in Shipped().Bands)
        {
            DeterministicRandom random = new(7UL);
            Dictionary<GreatRockContent, int> drawn = [];
            for (int i = 0; i < Rocks; i++)
            {
                GreatRockContent content = band.Roll(ref random);
                drawn[content] = drawn.GetValueOrDefault(content) + 1;
            }

            drawn.Keys.Should().BeEquivalentTo(band.Contents);
            foreach (GreatRockContent content in band.Contents)
            {
                ((double)drawn[content] / Rocks).Should().BeApproximately(content.Weight / 100d, 0.015d);
            }
        }
    }

    [Theory]
    [InlineData(36)]
    [InlineData(90)]
    public void ABand_WhoseSharesDoNotTotalAHundred_IsRefused(int nothing)
    {
        JsonNode treasure = JsonNode.Parse(ShippedConfig.Read("treasure.json"))!;
        treasure["greatRocks"]!["bands"]![0]!["contents"]![0]!["weight"] = nothing;

        Action load = () => TreasureTable.LoadFromJson(treasure.ToJsonString(), ShippedConfig.Items);

        load.Should().Throw<InvalidDataException>().WithMessage("*great rock band from tier 0*");
    }

    [Fact]
    public void ATreasureFile_WithoutGreatRockBands_IsRefused()
    {
        JsonNode treasure = JsonNode.Parse(ShippedConfig.Read("treasure.json"))!;
        treasure.AsObject().Remove("greatRocks");

        Action load = () => TreasureTable.LoadFromJson(treasure.ToJsonString(), ShippedConfig.Items);

        load.Should().Throw<InvalidDataException>().WithMessage("*greatRocks*bands*");
    }

    [Theory]
    [InlineData("starfall_ore")]
    [InlineData("no_such_item")]
    public void ARock_ThatWouldHoldIt_IsRefused(string item)
    {
        JsonNode treasure = JsonNode.Parse(ShippedConfig.Read("treasure.json"))!;
        treasure["greatRocks"]!["bands"]![0]!["contents"]![1]!["item"] = item;

        Action load = () => TreasureTable.LoadFromJson(treasure.ToJsonString(), ShippedConfig.Items);

        load.Should().Throw<InvalidDataException>().WithMessage("*rock*");
    }
}
