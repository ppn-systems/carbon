// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Auction;

/// <summary>
/// The auction house (ADR-086): sends the three auction requests and keeps the latest <see cref="AuctionPage"/> and
/// <see cref="AuctionOwnStatus"/> pushes (network thread) while the player wants the window.
/// </summary>
/// <param name="tcp">Gets the TCP session while the world session is ready, else <see langword="null"/>.</param>
public sealed class AuctionSession(Func<TcpSession?> tcp) : IAuctionSession
{
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private readonly Lock _gate = new();
    private AuctionContents? _active;
    private AuctionSearch _search = AuctionSearch.All;
    private AuctionEntry[] _found = [];
    private int _page;
    private int _total;
    private AuctionReply? _reply;
    private bool _wanted;

    /// <inheritdoc/>
    public AuctionContents? Active => Volatile.Read(ref _active);

    /// <inheritdoc/>
    public bool TryOpen()
    {
        lock (_gate)
        {
            _wanted = true;
            _reply = null;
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
            _reply = null;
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
        if (this.Active is null || _tcp() is not { IsConnected: true } session)
        {
            return false;
        }

        _ = SendAsync<AuctionCreate>(session, p =>
        {
            p.BagSlot = bagSlot;
            p.ExpectedItemId = itemId;
            p.ExpectedQuantity = quantity;
            p.Price = price;
        });
        return true;
    }

    /// <inheritdoc/>
    public bool TryBuy(ulong listingId, long price) => this.SendCommand(AuctionRequestKind.Buy, listingId, price);

    /// <inheritdoc/>
    public bool TryCancel(ulong listingId) => this.SendCommand(AuctionRequestKind.Cancel, listingId, 0L);

    /// <inheritdoc/>
    public bool TryClaim(ulong claimId) => this.SendCommand(AuctionRequestKind.Claim, claimId, 0L);

    /// <inheritdoc/>
    public bool TryTakeReply(out AuctionReply reply)
    {
        lock (_gate)
        {
            reply = _reply ?? default;
            bool any = _reply.HasValue;
            _reply = null;
            return any;
        }
    }

    /// <summary>Takes a page of the search (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnPage(AuctionPage pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        lock (_gate)
        {
            if (!_wanted)
            {
                return;
            }

            string[] sellers = pkt.SellerNames ?? [];
            byte[] own = pkt.Own ?? [];
            int count = Rows(pkt.ListingIds, pkt.Prices, pkt.SecondsLeft, pkt.ItemIds, pkt.Quantities);
            count = Math.Min(count, Math.Min(sellers.Length, own.Length));
            AuctionEntry[] found = new AuctionEntry[count];
            for (int i = 0; i < count; i++)
            {
                ItemSlot item = Item(i, pkt.ItemIds, pkt.Quantities, pkt.Durabilities, pkt.UpgradeLevels, pkt.EnchantLines, pkt.EnchantCounts, pkt.Sockets);
                found[i] = new AuctionEntry(pkt.ListingIds[i], pkt.Prices[i], pkt.SecondsLeft[i], sellers[i] ?? string.Empty, own[i] != 0, item);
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
    public void OnOwnStatus(AuctionOwnStatus pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        lock (_gate)
        {
            if (!_wanted)
            {
                return;
            }

            int count = Rows(pkt.Ids, pkt.Gold, pkt.SecondsLeft, pkt.ItemIds, pkt.Quantities);
            int listings = Math.Min(pkt.ListingCount, count);
            List<AuctionEntry> mine = new(listings);
            List<AuctionEntry> claims = new(count - listings);
            for (int i = 0; i < count; i++)
            {
                ItemSlot item = Item(i, pkt.ItemIds, pkt.Quantities, pkt.Durabilities, pkt.UpgradeLevels, pkt.EnchantLines, pkt.EnchantCounts, pkt.Sockets);
                (i < listings ? mine : claims).Add(new AuctionEntry(pkt.Ids[i], pkt.Gold[i], pkt.SecondsLeft[i], string.Empty, i < listings, item));
            }

            AuctionTerms terms = new(pkt.FeePercent, pkt.TaxPercent, pkt.MinFee, pkt.MinPrice, pkt.MaxPrice, pkt.MaxListings);
            Volatile.Write(ref _active, new AuctionContents(terms, _page, _total, _found, mine, claims));
        }
    }

    /// <summary>Takes a reply (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnResult(AuctionResult pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        AuctionSearch? again = null;
        lock (_gate)
        {
            if (!_wanted)
            {
                return;
            }

            _reply = new AuctionReply(pkt.Request, pkt.Result);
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

    private static int Rows(ulong[]? ids, long[]? gold, int[]? seconds, ushort[]? items, int[]? quantities) =>
        ids is null || gold is null || seconds is null || items is null || quantities is null
            ? 0
            : Math.Min(ids.Length, Math.Min(gold.Length, Math.Min(seconds.Length, Math.Min(items.Length, quantities.Length))));

    private static ItemSlot Item(
        int i, ushort[] ids, int[] quantities, float[]? durabilities, byte[]? upgrades, ulong[]? lines, byte[]? counts, ushort[]? sockets) =>
        ids[i] == 0 || quantities[i] <= 0
            ? ItemSlot.Empty
            : new ItemSlot(
                ids[i],
                quantities[i],
                InstanceId: 0UL,
                Durability: i < durabilities?.Length ? durabilities[i] : 0f,
                UpgradeLevel: i < upgrades?.Length ? upgrades[i] : (byte)0,
                FreshnessSeconds: 0f,
                Enchantments: new ItemEnchantments(i < lines?.Length ? lines[i] : 0UL, i < counts?.Length ? counts[i] : (byte)0),
                Sockets: new ItemSockets(i < sockets?.Length ? sockets[i] : (ushort)0));

    private static async Task SendAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TcpSession session, Action<TPacket> populate)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        try
        {
            using PacketScope<TPacket> lease = PacketFactory<TPacket>.Acquire();
            populate(lease.Value);
            await session.SendAsync(lease.Value, session.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
        }
    }

    private bool SendQuery(AuctionSearch search)
    {
        if (_tcp() is not { IsConnected: true } session)
        {
            return false;
        }

        _ = SendAsync<AuctionQuery>(session, p =>
        {
            p.Page = search.Page;
            p.Category = search.Category;
            p.Tier = search.Tier;
            p.Sort = search.Sort;
            p.ItemIds = [.. search.ItemIds];
        });
        return true;
    }

    private bool SendCommand(AuctionRequestKind action, ulong id, long price)
    {
        if (this.Active is null || _tcp() is not { IsConnected: true } session)
        {
            return false;
        }

        _ = SendAsync<AuctionCommand>(session, p =>
        {
            p.Action = action;
            p.Id = id;
            p.Price = price;
        });
        return true;
    }
}
