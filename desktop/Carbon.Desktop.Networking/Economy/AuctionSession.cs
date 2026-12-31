// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Auctions.C2S;
using Carbon.Contracts.Items.Auctions.S2C;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Economy;

/// <summary>
/// The auction house (ADR-086): sends the three auction requests and keeps the latest <see cref="ListAuctionsReply"/> and
/// <see cref="OwnAuctionsReply"/> (network thread) while the player wants the window.
/// </summary>
/// <param name="outbox">Where it sends from.</param>
internal sealed class AuctionSession(PacketOutbox outbox) : SessionFeature, IAuctionSession
{
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private readonly Lock _gate = new();
    private AuctionContents? _active;
    private AuctionSearch _search = AuctionSearch.All;
    private AuctionEntry[] _found = [];
    private int _page;
    private int _total;
    private ReplySlot<AuctionReply> _reply;
    private bool _wanted;

    /// <inheritdoc/>
    public AuctionContents? Active => Volatile.Read(ref _active);

    /// <inheritdoc/>
    public bool TryOpen()
    {
        lock (_gate)
        {
            _wanted = true;
            _reply.Clear();
            _search = AuctionSearch.All;
            _found = [];
            _page = 0;
            _total = 0;
        }

        return this.SendQuery(AuctionSearch.All);
    }

    /// <inheritdoc/>
    public void Close()
    {
        lock (_gate)
        {
            _wanted = false;
            _reply.Clear();
            Volatile.Write(ref _active, null);
        }
    }

    /// <inheritdoc/>
    public bool TrySearch(AuctionSearch search)
    {
        ArgumentNullException.ThrowIfNull(search);
        lock (_gate)
        {
            _search = search;
        }

        return this.Active is not null && this.SendQuery(search);
    }

    /// <inheritdoc/>
    public bool TryCreate(ushort bagSlot, ushort itemId, int quantity, long price)
    {
        if (this.Active is null || _outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<CreateAuction>(session, p =>
        {
            p.BagSlot = bagSlot;
            p.ExpectedItemId = itemId;
            p.ExpectedQuantity = quantity;
            p.Price = price;
        });
        return true;
    }

    /// <inheritdoc/>
    public bool TryBuy(ulong listingId, long price) => this.SendRequest<BuyAuction>(p => (p.ListingId, p.Price) = (listingId, price));

    /// <inheritdoc/>
    public bool TryCancel(ulong listingId) => this.SendRequest<CancelAuction>(p => p.ListingId = listingId);

    /// <inheritdoc/>
    public bool TryClaim(ulong claimId) => this.SendRequest<ClaimAuction>(p => p.ClaimId = claimId);

    /// <inheritdoc/>
    public bool TryTakeReply(out AuctionReply reply)
    {
        lock (_gate)
        {
            return _reply.TryTake(out reply);
        }
    }

    /// <summary>Takes a page of the search (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnPage(ListAuctionsReply pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        lock (_gate)
        {
            if (!_wanted)
            {
                return;
            }

            AuctionListingWire[] rows = pkt.Listings ?? [];
            AuctionEntry[] found = new AuctionEntry[rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                AuctionListingWire row = rows[i];
                found[i] = new AuctionEntry(row.ListingId, row.Price, row.SecondsLeft, row.SellerName ?? string.Empty, row.IsOwn, row.Stack.ToItem());
            }

            _found = found;
            _page = pkt.Page;
            _total = pkt.Total;
            if (_active is not null)
            {
                Volatile.Write(ref _active, _active with { Page = _page, Total = _total, Found = _found });
            }
        }
    }

    /// <summary>Takes the pushed own listings, claim box and terms (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnOwnStatus(OwnAuctionsReply pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        lock (_gate)
        {
            if (!_wanted)
            {
                return;
            }

            OwnListingWire[] listings = pkt.Listings ?? [];
            AuctionClaimWire[] claimRows = pkt.Claims ?? [];
            List<AuctionEntry> mine = new(listings.Length);
            List<AuctionEntry> claims = new(claimRows.Length);
            foreach (OwnListingWire row in listings)
            {
                mine.Add(new AuctionEntry(row.ListingId, row.Price, row.SecondsLeft, string.Empty, Own: true, row.Stack.ToItem()));
            }

            foreach (AuctionClaimWire row in claimRows)
            {
                claims.Add(new AuctionEntry(row.ListingId, row.Gold, SecondsLeft: 0, string.Empty, Own: false, row.Stack.ToItem()));
            }

            AuctionTerms terms = new(pkt.FeePercent, pkt.TaxPercent, pkt.MinFee, pkt.MinPrice, pkt.MaxPrice, pkt.MaxListings);
            Volatile.Write(ref _active, new AuctionContents(terms, _page, _total, _found, mine, claims));
        }
    }

    /// <summary>Takes a reply (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnResult(AuctionOutcomeReply pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        AuctionSearch? again = null;
        lock (_gate)
        {
            if (!_wanted)
            {
                return;
            }

            _reply.Put(new AuctionReply(pkt.Request, pkt.Result));
            if (pkt.Result == AuctionResultCode.OutOfReach || _active is null)
            {
                // It never opened, or the player walked away from the auctioneer.
                _wanted = false;
                Volatile.Write(ref _active, null);
            }
            else if (pkt.Request is AuctionRequestKind.Buy or AuctionRequestKind.Cancel or AuctionRequestKind.Create)
            {
                again = _search;
            }
        }

        // The page on screen is stale once a listing came or went, or the server said it had.
        if (again is not null)
        {
            _ = this.SendQuery(again);
        }
    }

    private bool SendQuery(AuctionSearch search)
    {
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<ListAuctions>(session, p =>
        {
            p.Page = search.Page;
            p.Category = search.Category;
            p.Tier = search.Tier;
            p.Sort = search.Sort;
            p.ItemIds = [.. search.ItemIds];
        });
        return true;
    }

    private bool SendRequest<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(Action<TPacket> fill)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        if (this.Active is null || _outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<TPacket>(session, fill);
        return true;
    }

    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<ListAuctionsReply>(this.OnPage));
        subscriptions.Add(tcp.On<OwnAuctionsReply>(this.OnOwnStatus));
        subscriptions.Add(tcp.On<AuctionOutcomeReply>(this.OnResult));
    }
}
