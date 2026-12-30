// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Session;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Auctions.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Economy;

/// <summary>Auction house packets (ADR-086). The handlers only hand the request to <see cref="IAuctionService"/>, which replies.</summary>
[PacketHandler("Carbon.Items.AuctionHouse")]
public sealed class AuctionHandlers
{
    private const string Budget = "items:auction";

    private readonly IAuctionService _auction;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="AuctionHandlers"/> class.</summary>
    public AuctionHandlers(IAuctionService auction, ISessionTransportRegistry transports)
    {
        _auction = auction ?? throw new ArgumentNullException(nameof(auction));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x5100</c>. Searches the listings.</summary>
    [PacketOpcode(ItemOpCode.ListAuctions)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleListAuctionsAsync(IPacketContext<ListAuctions> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Copied before the first await: the pooled context may be recycled while suspended (audit TS-4).
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        AuctionFilter filter = CreateFilter(context.Packet);
        await _auction.QueryAsync(connectionId, filter).ConfigureAwait(false);
    }

    private static AuctionFilter CreateFilter(ListAuctions p) =>
        new(p.Page, p.Category, p.Tier, p.Sort, p.ItemIds is { Length: > 0 } ? [.. p.ItemIds] : []);

    /// <summary>Opcode <c>0x5102</c>. Puts a bag stack up for sale; the reply follows once it is saved.</summary>
    [PacketOpcode(ItemOpCode.CreateAuction)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public async ValueTask HandleCreateAuctionAsync(IPacketContext<CreateAuction> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        CreateAuction p = context.Packet;
        (ushort slot, ushort item, int quantity, long price) = (p.BagSlot, p.ExpectedItemId, p.ExpectedQuantity, p.Price);
        await _auction.CreateAsync(connectionId, slot, item, quantity, price).ConfigureAwait(false);
    }

    /// <summary>Buys a listing. The reply follows once it is saved.</summary>
    [PacketOpcode(ItemOpCode.BuyAuction)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public ValueTask HandleBuyAuctionAsync(IPacketContext<BuyAuction> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        BuyAuction p = context.Packet;
        return _auction.BuyAsync(connectionId, unchecked((long)p.ListingId), p.Price);
    }

    /// <summary>Takes the own listing back. The reply follows once it is saved.</summary>
    [PacketOpcode(ItemOpCode.CancelAuction)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public ValueTask HandleCancelAuctionAsync(IPacketContext<CancelAuction> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        CancelAuction p = context.Packet;
        return _auction.CancelAsync(connectionId, unchecked((long)p.ListingId));
    }

    /// <summary>Claims an entry of the claim box. The reply follows once it is saved.</summary>
    [PacketOpcode(ItemOpCode.ClaimAuction)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public ValueTask HandleClaimAuctionAsync(IPacketContext<ClaimAuction> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        ClaimAuction p = context.Packet;
        return _auction.ClaimAsync(connectionId, unchecked((long)p.ClaimId));
    }
}
