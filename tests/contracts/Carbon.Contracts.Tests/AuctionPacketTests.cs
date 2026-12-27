// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Auctions.C2S;
using Carbon.Contracts.Items.Auctions.S2C;
using Carbon.Contracts.Items.Inventory;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contracts of the auction house (ADR-086 D10).</summary>
public sealed class AuctionPacketTests
{
    [Fact]
    public void Query_RoundTrip_KeepsEveryField()
    {
        using ListAuctions query = new() { Page = 7, Category = ItemCategory.Weapon, Tier = 2, Sort = AuctionSort.PriceDescending, ItemIds = [3, 9] };
        using ListAuctions copy = ListAuctions.Deserialize(query.Serialize());

        Assert.Equal((query.Page, query.Category, query.Tier, query.Sort), (copy.Page, copy.Category, copy.Tier, copy.Sort));
        Assert.Equal(query.ItemIds, copy.ItemIds);
    }

    [Fact]
    public void CreateAndCommand_RoundTrip_KeepEveryField()
    {
        using CreateAuction create = new() { BagSlot = 35, ExpectedItemId = 1234, ExpectedQuantity = 99, Price = 100_000_000L };
        using CreateAuction created = CreateAuction.Deserialize(create.Serialize());
        using AuctionCommand command = new() { Action = AuctionRequestKind.Claim, Id = ulong.MaxValue / 3, Price = 5L };
        using AuctionCommand commanded = AuctionCommand.Deserialize(command.Serialize());

        Assert.Equal(
            (create.BagSlot, create.ExpectedItemId, create.ExpectedQuantity, create.Price),
            (created.BagSlot, created.ExpectedItemId, created.ExpectedQuantity, created.Price));
        Assert.Equal((command.Action, command.Id, command.Price), (commanded.Action, commanded.Id, commanded.Price));
    }

    [Fact]
    public void Page_RoundTrip_KeepsEveryColumn()
    {
        using ListAuctionsReply page = new()
        {
            Page = 3,
            Total = 61,
            ListingIds = [42],
            Prices = [100_000_000L],
            SecondsLeft = [3600],
            SellerNames = ["Bình"],
            Own = [1],
            ItemIds = [9],
            Quantities = [3],
            Durabilities = [12.5f],
            UpgradeLevels = [6],
            EnchantLines = [0x8301_0204UL],
            EnchantCounts = [2],
            Sockets = [0x0401],
        };
        using ListAuctionsReply copy = ListAuctionsReply.Deserialize(page.Serialize());

        Assert.Equal((page.Page, page.Total), (copy.Page, copy.Total));
        Assert.Equal(page.ListingIds, copy.ListingIds);
        Assert.Equal(page.Prices, copy.Prices);
        Assert.Equal(page.SecondsLeft, copy.SecondsLeft);
        Assert.Equal(page.SellerNames, copy.SellerNames);
        Assert.Equal(page.Own, copy.Own);
        Assert.Equal(page.ItemIds, copy.ItemIds);
        Assert.Equal(page.Quantities, copy.Quantities);
        Assert.Equal(page.Durabilities, copy.Durabilities);
        Assert.Equal(page.UpgradeLevels, copy.UpgradeLevels);
        Assert.Equal(page.EnchantLines, copy.EnchantLines);
        Assert.Equal(page.EnchantCounts, copy.EnchantCounts);
        Assert.Equal(page.Sockets, copy.Sockets);
    }

    [Fact]
    public void OwnStatusAndResult_RoundTrip_KeepEveryField()
    {
        using OwnAuctionsReply status = new()
        {
            FeePercent = 2,
            TaxPercent = 5,
            MinFee = 1L,
            MinPrice = 1L,
            MaxPrice = 100_000_000L,
            MaxListings = 10,
            ListingCount = 1,
            Ids = [4, 5],
            Gold = [300L, 950L],
            SecondsLeft = [120, 0],
            ItemIds = [9, 0],
            Quantities = [3, 0],
            Durabilities = [12.5f, 0f],
            UpgradeLevels = [6, 0],
            EnchantLines = [7UL, 0UL],
            EnchantCounts = [1, 0],
            Sockets = [0x0401, 0],
        };
        using OwnAuctionsReply copy = OwnAuctionsReply.Deserialize(status.Serialize());
        using AuctionOutcomeReply result = new() { Request = AuctionRequestKind.Buy, Result = AuctionResultCode.PriceChanged, Id = 42UL };
        using AuctionOutcomeReply answered = AuctionOutcomeReply.Deserialize(result.Serialize());

        Assert.Equal(
            (status.FeePercent, status.TaxPercent, status.MinFee, status.MinPrice, status.MaxPrice, status.MaxListings, status.ListingCount),
            (copy.FeePercent, copy.TaxPercent, copy.MinFee, copy.MinPrice, copy.MaxPrice, copy.MaxListings, copy.ListingCount));
        Assert.Equal(status.Ids, copy.Ids);
        Assert.Equal(status.Gold, copy.Gold);
        Assert.Equal(status.SecondsLeft, copy.SecondsLeft);
        Assert.Equal(status.ItemIds, copy.ItemIds);
        Assert.Equal(status.Quantities, copy.Quantities);
        Assert.Equal(status.Durabilities, copy.Durabilities);
        Assert.Equal(status.UpgradeLevels, copy.UpgradeLevels);
        Assert.Equal(status.EnchantLines, copy.EnchantLines);
        Assert.Equal(status.EnchantCounts, copy.EnchantCounts);
        Assert.Equal(status.Sockets, copy.Sockets);
        Assert.Equal((result.Request, result.Result, result.Id), (answered.Request, answered.Result, answered.Id));
    }
}
