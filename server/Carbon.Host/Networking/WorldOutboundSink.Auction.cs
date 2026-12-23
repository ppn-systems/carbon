// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.S2C;
using Carbon.Items.Containers;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking;

// Auction house (ADR-086): one pooled packet per recipient.
internal sealed partial class WorldOutboundSink : IAuctionOutboundSink
{
    /// <inheritdoc/>
    public void SendAuctionPage(ulong connectionId, int page, AuctionSearchResult result, Guid viewerAccount, long nowUnixMs)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchAuctionPageAsync(conn, page, result, viewerAccount, nowUnixMs, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendAuctionOwnStatus(ulong connectionId, AuctionOwnView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchAuctionOwnStatusAsync(conn, view, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendAuctionResult(ulong connectionId, AuctionRequestKind request, AuctionResultCode result, long id)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchAuctionResultAsync(conn, request, result, id, _logger);
        }
    }

    internal static void PopulateAuctionPage(AuctionPage pkt, int page, AuctionSearchResult result, Guid viewerAccount, long nowUnixMs)
    {
        int count = result.Listings.Count;
        ulong[] ids = new ulong[count];
        long[] prices = new long[count];
        int[] seconds = new int[count];
        string[] sellers = new string[count];
        byte[] own = new byte[count];
        ItemSlot[] items = new ItemSlot[count];
        for (int i = 0; i < count; i++)
        {
            AuctionListingRecord listing = result.Listings[i];
            ids[i] = (ulong)listing.ListingId;
            prices[i] = listing.Price;
            seconds[i] = SecondsLeft(listing.ExpiresAtUnixMs, nowUnixMs);
            sellers[i] = listing.SellerName;
            own[i] = listing.SellerAccount == viewerAccount ? (byte)1 : (byte)0;
            items[i] = listing.Item;
        }

        pkt.Page = (ushort)page;
        pkt.Total = result.Total;
        pkt.ListingIds = ids;
        pkt.Prices = prices;
        pkt.SecondsLeft = seconds;
        pkt.SellerNames = sellers;
        pkt.Own = own;
        Columns columns = Columns.Of(items);
        (pkt.ItemIds, pkt.Quantities, pkt.Durabilities) = (columns.ItemIds, columns.Quantities, columns.Durabilities);
        (pkt.UpgradeLevels, pkt.EnchantLines, pkt.EnchantCounts) = (columns.UpgradeLevels, columns.EnchantLines, columns.EnchantCounts);
        pkt.Sockets = columns.Sockets;
    }

    internal static void PopulateAuctionOwnStatus(AuctionOwnStatus pkt, AuctionOwnView view)
    {
        int listings = view.Listings.Count;
        int count = listings + view.Claims.Count;
        ulong[] ids = new ulong[count];
        long[] gold = new long[count];
        int[] seconds = new int[count];
        ItemSlot[] items = new ItemSlot[count];
        for (int i = 0; i < count; i++)
        {
            if (i < listings)
            {
                AuctionListingRecord listing = view.Listings[i];
                (ids[i], gold[i], items[i]) = ((ulong)listing.ListingId, listing.Price, listing.Item);
                seconds[i] = SecondsLeft(listing.ExpiresAtUnixMs, view.NowUnixMs);
            }
            else
            {
                AuctionClaimRecord claim = view.Claims[i - listings];
                (ids[i], gold[i], items[i]) = ((ulong)claim.ListingId, claim.Gold, claim.Item);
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
        Columns columns = Columns.Of(items);
        (pkt.ItemIds, pkt.Quantities, pkt.Durabilities) = (columns.ItemIds, columns.Quantities, columns.Durabilities);
        (pkt.UpgradeLevels, pkt.EnchantLines, pkt.EnchantCounts) = (columns.UpgradeLevels, columns.EnchantLines, columns.EnchantCounts);
        pkt.Sockets = columns.Sockets;
    }

    private static int SecondsLeft(long expiresAtUnixMs, long nowUnixMs) =>
        (int)Math.Clamp((expiresAtUnixMs - nowUnixMs) / 1000L, 0L, int.MaxValue);

    private static async Task DispatchAuctionPageAsync(
        IConnection connection, int page, AuctionSearchResult result, Guid viewerAccount, long nowUnixMs, ILogger logger)
    {
        try
        {
            using PacketScope<AuctionPage> lease = PacketFactory<AuctionPage>.Acquire();
            PopulateAuctionPage(lease.Value, page, result, viewerAccount, nowUnixMs);
            await SendStreamAsync(connection, lease.Value).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(AuctionPage), ex);
        }
    }

    private static async Task DispatchAuctionOwnStatusAsync(IConnection connection, AuctionOwnView view, ILogger logger)
    {
        try
        {
            using PacketScope<AuctionOwnStatus> lease = PacketFactory<AuctionOwnStatus>.Acquire();
            PopulateAuctionOwnStatus(lease.Value, view);
            await SendStreamAsync(connection, lease.Value).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(AuctionOwnStatus), ex);
        }
    }

    private static async Task DispatchAuctionResultAsync(
        IConnection connection, AuctionRequestKind request, AuctionResultCode result, long id, ILogger logger)
    {
        try
        {
            using PacketScope<AuctionResult> lease = PacketFactory<AuctionResult>.Acquire();
            AuctionResult pkt = lease.Value;
            pkt.Request = request;
            pkt.Result = result;
            pkt.Id = unchecked((ulong)id);
            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(AuctionResult), ex);
        }
    }

    private readonly record struct Columns(
        ushort[] ItemIds, int[] Quantities, float[] Durabilities, byte[] UpgradeLevels, ulong[] EnchantLines, byte[] EnchantCounts, ushort[] Sockets)
    {
        public static Columns Of(IReadOnlyList<ItemSlot> items)
        {
            int count = items.Count;
            Columns columns = new(new ushort[count], new int[count], new float[count], new byte[count], new ulong[count], new byte[count], new ushort[count]);
            for (int i = 0; i < count; i++)
            {
                ItemSlot item = items[i];
                columns.ItemIds[i] = (ushort)item.ItemId;
                columns.Quantities[i] = item.Quantity;
                columns.Durabilities[i] = item.Durability;
                columns.UpgradeLevels[i] = item.UpgradeLevel;
                columns.EnchantLines[i] = item.Enchantments.PackedLines;
                columns.EnchantCounts[i] = item.Enchantments.AppliedCount;
                columns.Sockets[i] = item.Sockets.Packed;
            }

            return columns;
        }
    }
}
