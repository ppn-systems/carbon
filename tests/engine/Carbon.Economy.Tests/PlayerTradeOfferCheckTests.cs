// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Exchange;
using Carbon.Economy.Trading;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>What may be offered in a trade between two players, and in which order it is refused (ADR-059).</summary>
public sealed class PlayerTradeOfferCheckTests
{
    private const long Purse = 100L;

    [Theory]
    // Gold above the purse is named before anything else.
    [InlineData(101L, 10, 40, 0, PlayerTradeResult.GoldLimit)]
    [InlineData(101L, 1, 5, 1, PlayerTradeResult.GoldLimit)]
    [InlineData(-1L, 1, 5, 1, PlayerTradeResult.Invalid)]
    [InlineData(0L, 10, 0, 1, PlayerTradeResult.Invalid)]
    [InlineData(0L, 1, PlayerInventoryLayout.BagLimit, 1, PlayerTradeResult.Invalid)]
    [InlineData(0L, 1, 0, 0, PlayerTradeResult.Invalid)]
    [InlineData(0L, 1, 1, 1, PlayerTradeResult.OfferChanged)]
    [InlineData(0L, 1, 0, 6, PlayerTradeResult.OfferChanged)]
    [InlineData(100L, 1, 0, 5, PlayerTradeResult.None)]
    public void Read_Offer_AnswersTheFirstReasonAgainstIt(long gold, int count, int slot, int units, PlayerTradeResult expected)
    {
        ItemSlot[] bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        bag[0] = new ItemSlot(7, 5);
        PlayerTradeLine[] offered = new PlayerTradeLine[count];
        Array.Fill(offered, new PlayerTradeLine((ushort)slot, new ItemSlot(7, units)));
        PlayerTradeLine[] lines = new PlayerTradeLine[Math.Max(count, TradeAgreement.MaxLines)];

        PlayerTradeOfferCheck.Read(bag, Purse, gold, offered, lines).Should().Be(expected);
    }

    [Fact]
    public void Read_ASlotNamedTwiceOrAnotherItem_IsRefused()
    {
        ItemSlot[] bag = [new ItemSlot(7, 5), new ItemSlot(8, 5)];
        PlayerTradeLine[] lines = new PlayerTradeLine[TradeAgreement.MaxLines];
        PlayerTradeLine first = new(0, new ItemSlot(7, 1));

        PlayerTradeOfferCheck.Read(bag, Purse, 0L, [first, first], lines).Should().Be(PlayerTradeResult.Invalid);
        PlayerTradeOfferCheck.Read(bag, Purse, 0L, [new PlayerTradeLine(1, new ItemSlot(7, 1))], lines)
            .Should().Be(PlayerTradeResult.OfferChanged);
        PlayerTradeOfferCheck.Read(bag, Purse, 0L, [first, new PlayerTradeLine(2, new ItemSlot(7, 1))], lines)
            .Should().Be(PlayerTradeResult.Invalid, "a slot past the bag");
    }

    [Fact]
    public void Read_AGoodOffer_GivesTheLinesAsTheBagHoldsThem_AlsoInPlace()
    {
        ItemSlot[] bag = [new ItemSlot(7, 5, InstanceId: 3, UpgradeLevel: 2)];
        PlayerTradeLine[] lines = [new PlayerTradeLine(0, new ItemSlot(7, 4))];

        PlayerTradeOfferCheck.Read(bag, Purse, 0L, lines, lines).Should().Be(PlayerTradeResult.None);

        lines[0].Should().Be(new PlayerTradeLine(0, bag[0] with { Quantity = 4 }));
    }
}
