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
        using BuyAuction buy = new() { ListingId = ulong.MaxValue / 3, Price = 5L };
        using BuyAuction bought = BuyAuction.Deserialize(buy.Serialize());
        using CancelAuction cancel = new() { ListingId = 41UL };
        using CancelAuction cancelled = CancelAuction.Deserialize(cancel.Serialize());
        using ClaimAuction claim = new() { ClaimId = 42UL };
        using ClaimAuction claimed = ClaimAuction.Deserialize(claim.Serialize());

        Assert.Equal(
            (create.BagSlot, create.ExpectedItemId, create.ExpectedQuantity, create.Price),
            (created.BagSlot, created.ExpectedItemId, created.ExpectedQuantity, created.Price));
        Assert.Equal((buy.ListingId, buy.Price), (bought.ListingId, bought.Price));
        Assert.Equal((cancel.ListingId, claim.ClaimId), (cancelled.ListingId, claimed.ClaimId));
    }

    [Fact]
    public void Page_RoundTrip_KeepsEveryColumn()
    {
        using ListAuctionsReply page = new()
        {
            Page = 3,
            Total = 61,
            Listings =
            [
                new()
                {
                    ListingId = 42,
                    Price = 100_000_000L,
                    SecondsLeft = 3600,
                    SellerName = "Bình",
                    IsOwn = true,
                    Stack = new()
                    {
                        ItemId = 9,
                        Quantity = 3,
                        Durability = 12.5f,
                        UpgradeLevel = 6,
                        EnchantLines = 0x8301_0204UL,
                        EnchantCount = 2,
                        Sockets = 0x0401,
                    },
                },
            ],
        };
        using ListAuctionsReply copy = ListAuctionsReply.Deserialize(page.Serialize());

        Assert.Equal((page.Page, page.Total), (copy.Page, copy.Total));
        Assert.Equal(page.Listings, copy.Listings);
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
            Listings =
            [
                new()
                {
                    ListingId = 4,
                    Price = 300L,
                    SecondsLeft = 120,
                    Stack = new()
                    {
                        ItemId = 9,
                        Quantity = 3,
                        Durability = 12.5f,
                        UpgradeLevel = 6,
                        EnchantLines = 7UL,
                        EnchantCount = 1,
                        Sockets = 0x0401,
                    },
                },
            ],
            Claims = [new() { ListingId = 5, Gold = 950L }],
        };
        using OwnAuctionsReply copy = OwnAuctionsReply.Deserialize(status.Serialize());
        using AuctionOutcomeReply result = new() { Request = AuctionRequestKind.Buy, Result = AuctionResultCode.PriceChanged };
        using AuctionOutcomeReply answered = AuctionOutcomeReply.Deserialize(result.Serialize());

        Assert.Equal(
            (status.FeePercent, status.TaxPercent, status.MinFee, status.MinPrice, status.MaxPrice, status.MaxListings),
            (copy.FeePercent, copy.TaxPercent, copy.MinFee, copy.MinPrice, copy.MaxPrice, copy.MaxListings));
        Assert.Equal(status.Listings, copy.Listings);
        Assert.Equal(status.Claims, copy.Claims);
        Assert.Equal((result.Request, result.Result), (answered.Request, answered.Result));
    }
}
