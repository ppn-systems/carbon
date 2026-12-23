// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Items.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

// ADR-105 D7: the horse is bought, the wolf and the stag are crafted, and each costs hours of play.
public sealed class MountPriceTests
{
    [Fact]
    public void Mounts_AreBoughtOrCraftedAsDecided_WithTheDecidedDurability()
    {
        ItemCatalogEntry horse = Item(440);
        ItemCatalogEntry wolf = Item(441);
        ItemCatalogEntry stag = Item(442);

        new[] { horse.MountSpeed, wolf.MountSpeed, stag.MountSpeed }.Should().Equal(1.85f, 2f, 2.15f);
        new[] { horse.MaxDurability, wolf.MaxDurability, stag.MaxDurability }.Should().Equal(300f, 500f, 800f);
        new[] { horse.VendorBuyable, wolf.VendorBuyable, stag.VendorBuyable }.Should().Equal(true, false, false);
        horse.BasePrice.Should().Be(5000);
        ShippedConfig.Recipes.All.ToArray().Where(r => r.Id is 215 or 216).Select(r => r.Output.ItemId).Should().BeEquivalentTo([441U, 442U]);
    }

    [Fact]
    public void Mounts_CostHoursOfPlay_AndTheFasterOnesCostMore()
    {
        GearGrindModel model = new(3);
        double horse = model.Hours([Item(440)]).TotalHours;
        double wolf = model.Hours([Item(441)]).TotalHours;
        double stag = model.Hours([Item(442)]).TotalHours;

        horse.Should().BeInRange(5d, 10d);
        wolf.Should().BeInRange(5d, 12d).And.BeGreaterThan(horse);
        stag.Should().BeInRange(10d, 20d).And.BeGreaterThan(wolf);
    }

    private static ItemCatalogEntry Item(uint id) =>
        ShippedConfig.Items.TryGet(id, out ItemCatalogEntry? item) ? item : throw new System.InvalidOperationException($"item {id}");
}
