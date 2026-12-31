// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Economy;

[Table("auction_claims")]
[Index(nameof(CharacterId), nameof(IsClaimed), nameof(CreatedAtMs), IsOrdered = true)]
internal partial struct AuctionClaim
{
    [Key]
    public long ListingId;

    public Guid CharacterId;
    public long Gold;
    public long CreatedAtMs;
    public bool IsClaimed;

    [Index(IsOrdered = true)]
    public long ClaimedAtMs;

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
