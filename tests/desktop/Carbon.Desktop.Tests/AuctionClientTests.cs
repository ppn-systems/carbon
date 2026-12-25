// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Tests.Fakes;
using System;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Auction;
using Carbon.Desktop.Networking.Auction;
using Carbon.Items.Containers;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client side of the auction house (ADR-086): it keeps what was pushed only while the window is wanted.</summary>
public sealed class AuctionClientTests
{
    [Fact]
    public void Pushes_WhileTheWindowIsNotWanted_AreIgnored()
    {
        AuctionSession auction = new(Outbox.Offline);
        using AuctionPage page = Page();
        using AuctionOwnStatus own = Own();

        auction.OnPage(page);
        auction.OnOwnStatus(own);
        Assert.Null(auction.Active);

        _ = auction.TryOpen();
        auction.OnPage(page);
        auction.OnOwnStatus(own);
        Assert.NotNull(auction.Active);

        auction.Close();
        auction.OnOwnStatus(own);
        Assert.Null(auction.Active);
    }

    [Fact]
    public void Pushes_SplitListingsFromClaimsAndKeepThePage()
    {
        AuctionSession auction = new(Outbox.Offline);
        _ = auction.TryOpen();
        using AuctionPage page = Page();
        using AuctionOwnStatus own = Own();
        auction.OnPage(page);
        auction.OnOwnStatus(own);

        AuctionContents contents = auction.Active!;
        AuctionEntry found = Assert.Single(contents.Found);
        Assert.Equal((42UL, 300L, "Ann", 9u), (found.Id, found.Gold, found.Seller, found.Item.ItemId));
        Assert.Equal((4UL, 500L), (Assert.Single(contents.Mine).Id, contents.Mine[0].Gold));
        AuctionEntry claim = Assert.Single(contents.Claims);
        Assert.Equal((5UL, 950L, true), (claim.Id, claim.Gold, claim.Item.IsEmpty));
        Assert.Equal((2, 5), (contents.Terms.FeePercent, contents.Terms.TaxPercent));
    }

    [Fact]
    public void Result_ThatRefusesTheOpen_LeavesNoWindowAndIsReadOnce()
    {
        AuctionSession auction = new(Outbox.Offline);
        _ = auction.TryOpen();
        using AuctionResult refused = new() { Request = AuctionRequestKind.Query, Result = AuctionResultCode.OutOfReach };
        auction.OnResult(refused);

        Assert.True(auction.TryTakeReply(out AuctionReply reply));
        Assert.Equal(AuctionResultCode.OutOfReach, reply.Result);
        Assert.False(auction.TryTakeReply(out _));
        using AuctionOwnStatus late = Own();
        auction.OnOwnStatus(late);
        Assert.Null(auction.Active);
    }

    [Fact]
    public void Labels_OfAnUnchangedWindow_AllocateNothing()
    {
        AuctionContents contents = new(
            new AuctionTerms(2, 5, 1L, 1L, 100_000_000L, 10), 0, 1,
            [new AuctionEntry(1UL, 300L, 60, "Ann", false, ItemSlot.Empty)], [], []);
        IWorldInventoryView inventory = Substitute.For<IWorldInventoryView>();
        AuctionViewState view = new();
        view.Labels.Refresh(contents, view, inventory, ItemSlot.Empty, null);
        Assert.Single(view.Labels.Found);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            view.Labels.Refresh(contents, view, inventory, ItemSlot.Empty, null);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static AuctionPage Page() => new()
    {
        Total = 1,
        ListingIds = [42],
        Prices = [300L],
        SecondsLeft = [60],
        SellerNames = ["Ann"],
        Own = [0],
        ItemIds = [9],
        Quantities = [1],
        Durabilities = [1f],
        UpgradeLevels = [0],
        EnchantLines = [0UL],
        EnchantCounts = [0],
    };

    private static AuctionOwnStatus Own() => new()
    {
        FeePercent = 2,
        TaxPercent = 5,
        MinFee = 1L,
        MinPrice = 1L,
        MaxPrice = 100L,
        MaxListings = 10,
        ListingCount = 1,
        Ids = [4, 5],
        Gold = [500L, 950L],
        SecondsLeft = [60, 0],
        ItemIds = [9, 0],
        Quantities = [1, 0],
        Durabilities = [1f, 0f],
        UpgradeLevels = [0, 0],
        EnchantLines = [0UL, 0UL],
        EnchantCounts = [0, 0],
    };
}
