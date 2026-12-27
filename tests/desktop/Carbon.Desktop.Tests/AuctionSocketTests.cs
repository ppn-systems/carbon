// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Host.Networking.Sinks;
using Carbon.Desktop.Tests.Fakes;
using System;
using Carbon.Abstractions.Auction;
using Carbon.Contracts.Items.Auctions.S2C;
using Carbon.Desktop.Networking.Auction;
using Carbon.Items.Containers;
using Carbon.Items.Sockets;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// ADR-093: the auction converters, server columns to client entries over the wire, keep the gems of listings, search
/// results and claims.
/// </summary>
public sealed class AuctionSocketTests
{
    [Fact]
    public void ServerColumns_ReadByTheClient_KeepTheGemsOfEveryEntry()
    {
        ItemSlot found = new(9, 1, Sockets: new ItemSockets(0x0401));
        ItemSlot mine = new(9, 1, Sockets: new ItemSockets(0x0007));
        ItemSlot claimed = new(9, 1, Sockets: new ItemSockets(0x0f02));
        static AuctionListingRecord Listing(long id, ItemSlot item) => new(id, Guid.Empty, Guid.Empty, "Ann", item, 0, 0, 100L, 0L);
        using ListAuctionsReply page = new();
        using OwnAuctionsChangedEvent own = new();
        AuctionOutboundSink.PopulateListAuctionsReply(page, 0, new AuctionSearchResult(1, [Listing(1, found)]), Guid.NewGuid(), 0L);
        AuctionOutboundSink.PopulateOwnAuctionsChangedEvent(own, new AuctionOwnView(2, 5, 1L, 1L, 100L, 10, [Listing(2, mine)], [new AuctionClaimRecord(3, 0L, claimed)], 0L));
        using ListAuctionsReply receivedPage = ListAuctionsReply.Deserialize(page.Serialize());
        using OwnAuctionsChangedEvent receivedOwn = OwnAuctionsChangedEvent.Deserialize(own.Serialize());

        AuctionSession auction = new(Outbox.Offline);
        _ = auction.TryOpen();
        auction.OnPage(receivedPage);
        auction.OnOwnStatus(receivedOwn);

        Assert.Equal(found.Sockets, Assert.Single(auction.Active!.Found).Item.Sockets);
        Assert.Equal(mine.Sockets, Assert.Single(auction.Active!.Mine).Item.Sockets);
        Assert.Equal(claimed.Sockets, Assert.Single(auction.Active!.Claims).Item.Sockets);
    }
}
