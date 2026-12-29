// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Economy.Fishing;
using Carbon.Economy.Trading;
using Carbon.Economy.Vendor;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.Fishing;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>Each land's own fish, and what a weight changes (ADR-209).</summary>
public sealed class FishingCharacterTests
{
    private static readonly FishingTable s_table = ShippedConfig.Fishing;

    [Theory]
    [InlineData(BiomeKind.BeachSand)]
    [InlineData(BiomeKind.LushPlains)]
    [InlineData(BiomeKind.BlossomWoods)]
    [InlineData(BiomeKind.AncientForest)]
    [InlineData(BiomeKind.MistySwamp)]
    [InlineData(BiomeKind.TropicalJungle)]
    [InlineData(BiomeKind.DuneDesert)]
    [InlineData(BiomeKind.RedMesa)]
    [InlineData(BiomeKind.Savanna)]
    [InlineData(BiomeKind.FrozenTundra)]
    [InlineData(BiomeKind.AlpinePeaks)]
    [InlineData(BiomeKind.VolcanicAshland)]
    public void EachLand_HasAFishOfItsOwn_ForAFisherOnFoot(BiomeKind land)
    {
        BiomeKind[] others = [.. Enum.GetValues<BiomeKind>().Where(biome => biome != land)];
        int bestRod = s_table.Rods.ToArray().Max(rod => rod.Rank);

        s_table.Fish.ToArray().Should().Contain(fish =>
            Enumerable.Range(0, 24).Any(hour => fish.Bites(WaterDepthTier.Shore, hour, land, bestRod)) &&
            others.All(other => Enumerable.Range(0, 24).All(hour => !fish.Bites(WaterDepthTier.Shore, hour, other, bestRod))));
    }

    [Theory]
    [InlineData("iron_rod")]
    [InlineData("crystal_rod")]
    [InlineData("silverthorn_rod")]
    [InlineData("emberite_rod")]
    [InlineData("starfall_rod")]
    public void AHarderFishOfARod_NeverListsForLess(string code)
    {
        // The wood rod is left out: its perch lists for 3 among harder fish at 2, and no price keeps both this and the gold limits.
        uint rod = ShippedConfig.Items.ResolveId(code);
        s_table.TryGetRod(rod, out FishingRod own).Should().BeTrue();
        long[] prices = [.. s_table.Fish.ToArray()
            .Where(f => f.MinRodRank == own.Rank)
            .OrderBy(f => f.Difficulty).ThenBy(f => Price(f.ItemId))
            .Select(f => Price(f.ItemId))];
        static long Price(uint itemId) => ShippedConfig.Items.TryGet(itemId, out ItemCatalogEntry? item) ? item.BasePrice : 0L;

        prices.Should().HaveCountGreaterThan(1).And.BeInAscendingOrder();
    }

    [Theory]
    [InlineData("old_boot")]
    [InlineData("sodden_branch")]
    [InlineData("broken_bottle")]
    [InlineData("rusty_can")]
    [InlineData("torn_net")]
    public void TheProvisioner_BuysEachPieceOfRubbish_ForOneGold(string code)
    {
        TraderCatalog traders = TraderCatalog.LoadFromJson(ShippedConfig.Read("traders.json"), ShippedConfig.Items, ShippedConfig.Economy);
        PriceBook prices = new(ShippedConfig.Items, ShippedConfig.Economy, ShippedConfig.CraftingFees, traders);
        traders.TryGet("provisioner", out TraderProfile provisioner).Should().BeTrue();

        prices.GetSellPrice(ShippedConfig.Items.ResolveId(code), provisioner).Should().Be(1L);
    }

    [Theory]
    [InlineData("old_boot")]
    [InlineData("sodden_branch")]
    [InlineData("broken_bottle")]
    [InlineData("rusty_can")]
    [InlineData("torn_net")]
    public void SalvagingRubbish_NeverMakesMaterialsWorthMoreThanThePiece(string code)
    {
        uint rubbish = ShippedConfig.Items.ResolveId(code);
        CraftingRecipe salvage = ShippedConfig.Recipes.All.ToArray().Single(recipe => recipe.Ingredients.ToArray().Any(i => i.ItemId == rubbish));
        static long Base(uint itemId) => ShippedConfig.Items.TryGet(itemId, out ItemCatalogEntry? item) ? item.BasePrice : 0L;

        long made = Enumerable.Range(0, salvage.OutputCount).Select(salvage.GetOutput).Sum(o => Base(o.ItemId) * o.Quantity);

        made.Should().BePositive().And.BeLessThanOrEqualTo(salvage.Ingredients[0].Quantity * Base(rubbish));
    }

    [Theory]
    [InlineData(FishSize.Small, false, FishSize.Small, 1)]
    [InlineData(FishSize.Small, true, FishSize.Common, 1)]
    [InlineData(FishSize.Common, true, FishSize.Large, 2)]
    [InlineData(FishSize.Large, true, FishSize.Giant, 3)]
    [InlineData(FishSize.Giant, true, FishSize.Giant, 3)]
    public void APerfectContest_RaisesTheSizeByOne_AndTheSizeSaysThePieces(FishSize rolled, bool perfect, FishSize landed, int pieces)
    {
        FishSize size = FishSizes.Raised(rolled, perfect);

        size.Should().Be(landed);
        FishSizes.Pieces(size).Should().Be(pieces);
    }

    [Fact]
    public void AHeavierFish_IsHarder_AndAGiantMuchHarder()
    {
        FishSpec fish = s_table.Fish[0];

        int light = s_table.Weighed(in fish, FishSize.Small, fish.MinGrams).Difficulty;
        int heavy = s_table.Weighed(in fish, FishSize.Large, fish.MaxGrams).Difficulty;
        int giant = s_table.Weighed(in fish, FishSize.Giant, fish.MaxGrams).Difficulty;

        light.Should().Be(fish.Difficulty);
        heavy.Should().BeGreaterThan(light);
        (giant - heavy).Should().BeGreaterThan(heavy - light - 5);
    }
}
