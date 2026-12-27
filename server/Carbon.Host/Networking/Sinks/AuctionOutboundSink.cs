// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Auctions.S2C;
using Carbon.Host.Networking.Columns;
using Carbon.Host.Networking.Rows;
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
    public void SendOwnAuctionsReply(ulong connectionId, AuctionOwnView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchOwnAuctionsReplyAsync(conn, view, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendAuctionOutcomeReply(ulong connectionId, AuctionRequestKind request, AuctionResultCode result, long id)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchAuctionOutcomeReplyAsync(conn, request, result, id, _sender);
        }
    }

    internal static void PopulateListAuctionsReply(ListAuctionsReply pkt, int page, AuctionSearchResult result, Guid viewerAccount, long nowUnixMs)
    {
        AuctionListingWire[] listings = new AuctionListingWire[result.Listings.Count];
        for (int i = 0; i < listings.Length; i++)
        {
            AuctionListingRecord listing = result.Listings[i];
            listings[i] = new AuctionListingWire
            {
                ListingId = (ulong)listing.ListingId,
                Price = listing.Price,
                SecondsLeft = ExpiryColumn.SecondsLeft(listing.ExpiresAtUnixMs, nowUnixMs),
                SellerName = listing.SellerName,
                IsOwn = listing.SellerAccount == viewerAccount,
                Stack = listing.Item.ToStackWire(),
            };
        }

        pkt.Page = (ushort)page;
        pkt.Total = result.Total;
        pkt.Listings = listings;
    }

    internal static void PopulateOwnAuctionsReply(OwnAuctionsReply pkt, AuctionOwnView view)
    {
        OwnListingWire[] listings = new OwnListingWire[view.Listings.Count];
        for (int i = 0; i < listings.Length; i++)
        {
            AuctionListingRecord listing = view.Listings[i];
            listings[i] = new OwnListingWire
            {
                ListingId = (ulong)listing.ListingId,
                Price = listing.Price,
                SecondsLeft = ExpiryColumn.SecondsLeft(listing.ExpiresAtUnixMs, view.NowUnixMs),
                Stack = listing.Item.ToStackWire(),
            };
        }

        AuctionClaimWire[] claims = new AuctionClaimWire[view.Claims.Count];
        for (int i = 0; i < claims.Length; i++)
        {
            AuctionClaimRecord claim = view.Claims[i];
            claims[i] = new AuctionClaimWire { ListingId = (ulong)claim.ListingId, Gold = claim.Gold, Stack = claim.Item.ToStackWire() };
        }

        pkt.FeePercent = view.FeePercent;
        pkt.TaxPercent = view.TaxPercent;
        pkt.MinFee = view.MinFee;
        pkt.MinPrice = view.MinPrice;
        pkt.MaxPrice = view.MaxPrice;
        pkt.MaxListings = view.MaxListings;
        pkt.Listings = listings;
        pkt.Claims = claims;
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

    private static async Task DispatchOwnAuctionsReplyAsync(IConnection connection, AuctionOwnView view, StreamSender sender)
    {
        try
        {
            using PacketScope<OwnAuctionsReply> lease = PacketFactory<OwnAuctionsReply>.Acquire();
            PopulateOwnAuctionsReply(lease.Value, view);
            await StreamSender.WriteAsync(connection, lease.Value).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(OwnAuctionsReply), ex);
        }
    }

    private static async Task DispatchAuctionOutcomeReplyAsync(
        IConnection connection, AuctionRequestKind request, AuctionResultCode result, long id, StreamSender sender)
    {
        try
        {
            using PacketScope<AuctionOutcomeReply> lease = PacketFactory<AuctionOutcomeReply>.Acquire();
            AuctionOutcomeReply pkt = lease.Value;
            pkt.Request = request;
            pkt.Result = result;
            pkt.Id = unchecked((ulong)id);
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(AuctionOutcomeReply), ex);
        }
    }
}
