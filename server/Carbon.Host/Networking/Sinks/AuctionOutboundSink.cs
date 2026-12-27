// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Auctions.S2C;
using Carbon.Host.Networking.Columns;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

/// <summary>The auction house (ADR-086): one pooled packet per recipient.</summary>
internal sealed class AuctionOutboundSink : IAuctionOutboundSink
{
    private readonly StreamSender _sender;

    public AuctionOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendListAuctionsReply(ulong connectionId, int page, AuctionSearchResult result, Guid viewerAccount, long nowUnixMs)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchListAuctionsReplyAsync(conn, page, result, viewerAccount, nowUnixMs, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendOwnAuctionsChangedEvent(ulong connectionId, AuctionOwnView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchOwnAuctionsChangedEventAsync(conn, view, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendAuctionResultEvent(ulong connectionId, AuctionRequestKind request, AuctionResultCode result, long id)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchAuctionResultEventAsync(conn, request, result, id, _sender);
        }
    }

    internal static void PopulateListAuctionsReply(ListAuctionsReply pkt, int page, AuctionSearchResult result, Guid viewerAccount, long nowUnixMs)
    {
        int count = result.Listings.Count;
        ulong[] ids = new ulong[count];
        long[] prices = new long[count];
        int[] seconds = new int[count];
        string[] sellers = new string[count];
        byte[] own = new byte[count];
        ItemColumns columns = ItemColumns.Create(count);
        for (int i = 0; i < count; i++)
        {
            AuctionListingRecord listing = result.Listings[i];
            ids[i] = (ulong)listing.ListingId;
            prices[i] = listing.Price;
            seconds[i] = ExpiryColumn.SecondsLeft(listing.ExpiresAtUnixMs, nowUnixMs);
            sellers[i] = listing.SellerName;
            own[i] = listing.SellerAccount == viewerAccount ? (byte)1 : (byte)0;
            columns.Set(i, listing.Item);
        }

        pkt.Page = (ushort)page;
        pkt.Total = result.Total;
        pkt.ListingIds = ids;
        pkt.Prices = prices;
        pkt.SecondsLeft = seconds;
        pkt.SellerNames = sellers;
        pkt.Own = own;
        (pkt.ItemIds, pkt.Quantities, pkt.Durabilities) = (columns.ItemIds, columns.Quantities, columns.Durabilities);
        (pkt.UpgradeLevels, pkt.EnchantLines, pkt.EnchantCounts) = (columns.UpgradeLevels, columns.EnchantLines, columns.EnchantCounts);
        pkt.Sockets = columns.Sockets;
    }

    internal static void PopulateOwnAuctionsChangedEvent(OwnAuctionsChangedEvent pkt, AuctionOwnView view)
    {
        int listings = view.Listings.Count;
        int count = listings + view.Claims.Count;
        ulong[] ids = new ulong[count];
        long[] gold = new long[count];
        int[] seconds = new int[count];
        ItemColumns columns = ItemColumns.Create(count);
        for (int i = 0; i < count; i++)
        {
            if (i < listings)
            {
                AuctionListingRecord listing = view.Listings[i];
                (ids[i], gold[i]) = ((ulong)listing.ListingId, listing.Price);
                columns.Set(i, listing.Item);
                seconds[i] = ExpiryColumn.SecondsLeft(listing.ExpiresAtUnixMs, view.NowUnixMs);
            }
            else
            {
                AuctionClaimRecord claim = view.Claims[i - listings];
                (ids[i], gold[i]) = ((ulong)claim.ListingId, claim.Gold);
                columns.Set(i, claim.Item);
            }
        }

        pkt.FeePercent = view.FeePercent;
        pkt.TaxPercent = view.TaxPercent;
        pkt.MinFee = view.MinFee;
        pkt.MinPrice = view.MinPrice;
        pkt.MaxPrice = view.MaxPrice;
        pkt.MaxListings = view.MaxListings;
        pkt.ListingCount = (byte)listings;
        pkt.Ids = ids;
        pkt.Gold = gold;
        pkt.SecondsLeft = seconds;
        (pkt.ItemIds, pkt.Quantities, pkt.Durabilities) = (columns.ItemIds, columns.Quantities, columns.Durabilities);
        (pkt.UpgradeLevels, pkt.EnchantLines, pkt.EnchantCounts) = (columns.UpgradeLevels, columns.EnchantLines, columns.EnchantCounts);
        pkt.Sockets = columns.Sockets;
    }

    private static async Task DispatchListAuctionsReplyAsync(
        IConnection connection, int page, AuctionSearchResult result, Guid viewerAccount, long nowUnixMs, StreamSender sender)
    {
        try
        {
            using PacketScope<ListAuctionsReply> lease = PacketFactory<ListAuctionsReply>.Acquire();
            PopulateListAuctionsReply(lease.Value, page, result, viewerAccount, nowUnixMs);
            await StreamSender.WriteAsync(connection, lease.Value).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(ListAuctionsReply), ex);
        }
    }

    private static async Task DispatchOwnAuctionsChangedEventAsync(IConnection connection, AuctionOwnView view, StreamSender sender)
    {
        try
        {
            using PacketScope<OwnAuctionsChangedEvent> lease = PacketFactory<OwnAuctionsChangedEvent>.Acquire();
            PopulateOwnAuctionsChangedEvent(lease.Value, view);
            await StreamSender.WriteAsync(connection, lease.Value).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(OwnAuctionsChangedEvent), ex);
        }
    }

    private static async Task DispatchAuctionResultEventAsync(
        IConnection connection, AuctionRequestKind request, AuctionResultCode result, long id, StreamSender sender)
    {
        try
        {
            using PacketScope<AuctionResultEvent> lease = PacketFactory<AuctionResultEvent>.Acquire();
            AuctionResultEvent pkt = lease.Value;
            pkt.Request = request;
            pkt.Result = result;
            pkt.Id = unchecked((ulong)id);
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(AuctionResultEvent), ex);
        }
    }
}
