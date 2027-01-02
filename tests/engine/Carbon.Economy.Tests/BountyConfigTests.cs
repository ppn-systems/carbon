// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using Carbon.Economy.Config;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>The bounty gold cap of <c>economy.json</c>.</summary>
public sealed class BountyConfigTests
{
    private const string Shipped = "\"goldRankFactors\": [0.95, 1, 1.02, 1.03, 1.2, 1.5, 4, 6]";

    [Fact]
    public void LoadFromJson_BountyCapOfNothing_IsRejected()
    {
        string json = ShippedConfig.Read("economy.json");
        json.Should().Contain("\"goldPerStage\": 10", "the case must change the shipped document");

        Action load = () => EconomyConfig.LoadFromJson(json.Replace("\"goldPerStage\": 10", "\"goldPerStage\": 0", StringComparison.Ordinal));

        load.Should().Throw<InvalidDataException>().WithMessage("*goldPerStage*");
    }

    [Theory]
    [InlineData("[0.6, 0.7, 0.8, 1, 1.2, 1.5, 4]")]
    [InlineData("[0, 0.7, 0.8, 1, 1.2, 1.5, 4, 6]")]
    [InlineData("[0.6, 0.7, 0.8, 1, 1, 1.5, 4, 6]")]
    [InlineData("[0.6, 0.7, 0.8, 1, 1.2, 1.5, 4, 101]")]
    public void LoadFromJson_RankFactorsThatDoNotRise_AreRejected(string factors)
    {
        string json = ShippedConfig.Read("economy.json");
        json.Should().Contain(Shipped, "the case must change the shipped document");

        Action load = () => EconomyConfig.LoadFromJson(json.Replace(Shipped, "\"goldRankFactors\": " + factors, StringComparison.Ordinal));

        load.Should().Throw<InvalidDataException>().WithMessage("*goldRankFactors*");
    }

    [Fact]
    public void GoldCap_OfTheShippedRanks_GrowsWithTheStageAndTheRank()
    {
        BountyConfig bounty = EconomyConfig.LoadFromJson(ShippedConfig.Read("economy.json")).Bounty;

        Enumerable.Range(0, 8).Select(slot => bounty.GetGoldCap(6, slot)).Should().Equal(57L, 60L, 61L, 62L, 72L, 90L, 240L, 360L);
        bounty.GetGoldCap(0, 7).Should().Be(bounty.GetGoldCap(1, 7), "a stage is at least 1");
    }

    [Fact]
    public void GoldRankFactors_AsShipped_RiseAndLieAboveNineTenths()
    {
        BountyConfig bounty = EconomyConfig.LoadFromJson(ShippedConfig.Read("economy.json")).Bounty;

        bounty.GoldRankFactors.Should().BeInAscendingOrder().And.OnlyHaveUniqueItems().And.OnlyContain(f => f > 0.9d);
    }
}
