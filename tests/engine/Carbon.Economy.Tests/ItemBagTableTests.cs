// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Carbon.Economy.Bags;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>What the shipped bags give, and what the loader refuses (ADR-230 D1, D2).</summary>
public sealed class ItemBagTableTests
{
    private static readonly ItemBagTable s_bags = ItemBagTable.LoadFromJson(ShippedConfig.Read(ItemBagTable.FileName), ShippedConfig.Items);

    [Fact]
    public void EveryShippedBag_GivesOnlyThingsOfItsTable_InTheStatedNumberOfDraws()
    {
        s_bags.All.Should().HaveCount(9);
        DeterministicRandom random = new(230UL);
        foreach (ItemBag bag in s_bags.All)
        {
            HashSet<uint> held = [.. bag.Contents.SelectMany(static line => line.Items)];
            for (int i = 0; i < 500; i++)
            {
                ItemBagDrop[] drops = bag.Draw(ref random);
                drops.Should().NotBeEmpty().And.OnlyContain(drop => held.Contains(drop.ItemId));
                drops.Length.Should().BeLessThanOrEqualTo(bag.Picks);
                drops.Sum(static drop => drop.Count).Should().BeInRange(
                    bag.Picks * bag.Contents.Min(static line => line.Min), bag.Picks * bag.Contents.Max(static line => line.Max));
            }
        }
    }

    [Theory]
    [InlineData("gem_bag_1", "_1")]
    [InlineData("gem_bag_2", "_2")]
    [InlineData("gem_bag_3", "_3")]
    public void AGemBag_AlwaysGivesOneGemOfItsLevel(string code, string level)
    {
        s_bags.TryGet(ShippedConfig.Items.ResolveId(code), out ItemBag? bag).Should().BeTrue();
        DeterministicRandom random = new(230UL);
        for (int i = 0; i < 500; i++)
        {
            ItemBagDrop drop = bag!.Draw(ref random).Should().ContainSingle().Subject;
            drop.Count.Should().Be(1);
            ShippedConfig.Items.TryGet(drop.ItemId, out ItemCatalogEntry? gem).Should().BeTrue();
            gem!.Code.Should().EndWith(level);
        }
    }

    // What a shop pays for a bag is less than it pays for what is in one on the mean (gems are bought by nobody).
    [Fact]
    public void OpeningABag_IsNeverWorseThanSellingIt()
    {
        foreach (ItemBag bag in s_bags.All)
        {
            double inside = bag.Picks * bag.Contents.Sum(line =>
                line.Weight * line.Items.Average(static id => (double)Price(id)) * (line.Min + line.Max) / 2d) / bag.Contents.Sum(static line => line.Weight);
            long own = Price(bag.ItemId);

            if (own > 0L)
            {
                ((double)own).Should().BeLessThan(inside, $"bag {bag.ItemId}");
            }
        }
    }

    [Theory]
    [InlineData("\"tower_bag_1\", \"picks\": 1", "\"tower_bag_1\", \"picks\": 2", "bagPlaces")]
    [InlineData("\"iron_ingot\"", "\"iron_ingto\"", "unknown item 'iron_ingto'")]
    [InlineData("\"weight\": 50", "\"weight\": 0", "positive weight")]
    [InlineData("\"item\": \"gem_bag_3\"", "\"item\": \"gem_bag_2\"", "listed twice")]
    public void ADocumentThatDoesNotFit_IsRefused(string shipped, string broken, string says)
    {
        string json = ShippedConfig.Read(ItemBagTable.FileName);
        json.Should().Contain(shipped);

        Action load = () => ItemBagTable.LoadFromJson(json.Replace(shipped, broken, StringComparison.Ordinal), ShippedConfig.Items);

        load.Should().Throw<InvalidDataException>().WithMessage($"*{says}*");
    }

    [Fact]
    public void ABagWithoutContents_IsRefused()
    {
        Action load = () => ItemBagTable.LoadFromJson(null, ShippedConfig.Items);

        load.Should().Throw<InvalidDataException>().WithMessage("*has no contents*");
    }

    private static long Price(uint itemId) =>
        ShippedConfig.Items.TryGet(itemId, out ItemCatalogEntry? item) ? item.BasePrice : 0L;
}
