// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Economy;

[Table("auction_listings")]
[Index(nameof(State), nameof(ExpiresAtMs), nameof(ListingId), IsOrdered = true)]
[Index(nameof(State), nameof(Price), nameof(ListingId), IsOrdered = true)]
[Index(nameof(State), nameof(NegatedPrice), nameof(ListingId), IsOrdered = true)]
[Index(nameof(SellerId), nameof(State))]
internal partial struct AuctionListing
{
    [Key]
    public long ListingId;

    public byte State;
    public Guid SellerId;
    public Guid SellerAccount;
    public string SellerName;
    public byte Category;
    public byte Tier;
    public long Price;
    public long NegatedPrice;
    public long ExpiresAtMs;
    public uint ItemId;
    public int Quantity;
    public ulong InstanceId;
    public float Durability;
    public byte UpgradeLevel;
    public float FreshnessSeconds;
    public ulong EnchantLines;
    public byte EnchantCount;
    public ushort Sockets;
}
