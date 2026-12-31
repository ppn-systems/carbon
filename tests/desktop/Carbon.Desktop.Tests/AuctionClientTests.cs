// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Auctions.S2C;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Economy.Auction;
using Carbon.Desktop.Networking.Economy;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Containers;
using Carbon.Testing;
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
        using ListAuctionsReply page = Page();
        using OwnAuctionsReply own = Own();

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
        using ListAuctionsReply page = Page();
        using OwnAuctionsReply own = Own();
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
        using AuctionOutcomeReply refused = new() { Request = AuctionRequestKind.Query, Result = AuctionResultCode.OutOfReach };
        auction.OnResult(refused);

        Assert.True(auction.TryTakeReply(out AuctionReply reply));
        Assert.Equal(AuctionResultCode.OutOfReach, reply.Result);
        Assert.False(auction.TryTakeReply(out _));
        using OwnAuctionsReply late = Own();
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
        view.Labels.Refresh(contents, view, inventory);
        Assert.Single(view.Labels.Found);

        AllocationResult window = AllocationProbe.Measure(100, warmupIterations: 100, _ => view.Labels.Refresh(contents, view, inventory));

        Assert.True(window.Bytes == 0L, window.ToString());
    }

    private static ListAuctionsReply Page() => new()
    {
        Total = 1,
        Listings =
        [
            new AuctionListingWire
            {
                ListingId = 42,
                Price = 300L,
                SecondsLeft = 60,
                SellerName = "Ann",
                Stack = new ItemStackWire { ItemId = 9, Quantity = 1, Durability = 1f },
            },
        ],
    };

    private static OwnAuctionsReply Own() => new()
    {
        FeePercent = 2,
        TaxPercent = 5,
        MinFee = 1L,
        MinPrice = 1L,
        MaxPrice = 100L,
        MaxListings = 10,
        Listings = [new OwnListingWire { ListingId = 4, Price = 500L, SecondsLeft = 60, Stack = new ItemStackWire { ItemId = 9, Quantity = 1, Durability = 1f } }],
        Claims = [new AuctionClaimWire { ListingId = 5, Gold = 950L }],
    };
}
