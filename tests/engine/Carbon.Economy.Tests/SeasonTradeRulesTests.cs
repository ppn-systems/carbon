// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Contracts.Common.Seasons;
using Carbon.Economy.Seasons;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>Which kills give a season token and what a trade does to a bag (ADR-109 D2, D3).</summary>
public sealed class SeasonTradeRulesTests
{
    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(Path.Combine(AppContext.BaseDirectory, "config"));

    private static Festival Christmas => s_economy.Festivals!.Get(SeasonKind.Christmas)!;

    [Theory]
    [InlineData(15, 20, true)]
    [InlineData(14, 20, false)]
    [InlineData(40, 20, true)]
    public void CountsForToken_AKill_CountsUntilFiveStagesBelow(int monsterLevel, int stage, bool counts) =>
        s_economy.Seasons!.CountsForToken(monsterLevel, stage).Should().Be(counts);

    [Theory]
    [InlineData(0f, true)]
    [InlineData(0.079f, true)]
    [InlineData(0.08f, false)]
    [InlineData(0.99f, false)]
    public void DropsToken_ADraw_DropsBelowTheChance(float draw, bool drops) => s_economy.Seasons!.DropsToken(draw).Should().Be(drops);

    [Theory]
    [InlineData(24, 1, true)]
    [InlineData(23, 1, false)]
    [InlineData(48, 2, true)]
    [InlineData(47, 2, false)]
    public void TryTrade_TokensAgainstGoods_AllOrNothing(int tokens, int quantity, bool traded)
    {
        ushort tree = Id("christmas_tree");
        Christmas.TryGetOffer(tree, out FestivalOffer offer).Should().BeTrue();
        ItemSlot[] bag = new ItemSlot[3];
        bag[0] = new ItemSlot((ushort)Christmas.TokenItemId, tokens);

        Christmas.TryTrade(bag, in offer, (ushort)quantity, s_economy.ItemRules.Items, out InventoryContainer after).Should().Be(traded);

        bag[0].Quantity.Should().Be(tokens, "the bag itself is not touched");
        if (traded)
        {
            Count(after, tree).Should().Be(quantity);
            Count(after, Christmas.TokenItemId).Should().Be(tokens - (offer.Tokens * quantity));
        }
    }

    [Fact]
    public void TryTrade_NoRoomForTheGoods_Fails()
    {
        Christmas.TryGetOffer(Id("christmas_tree"), out FestivalOffer offer).Should().BeTrue();
        ItemSlot[] bag = [new ItemSlot((ushort)Christmas.TokenItemId, 99)];

        Christmas.TryTrade(bag, in offer, 1, s_economy.ItemRules.Items, out _).Should().BeFalse();
    }

    private static ushort Id(string code) => (ushort)s_economy.ItemRules.ItemCatalog.ResolveId(code);

    private static int Count(InventoryContainer bag, uint itemId)
    {
        int total = 0;
        foreach (ItemSlot slot in bag.Slots)
        {
            total += slot.ItemId == itemId ? slot.Quantity : 0;
        }

        return total;
    }
}
