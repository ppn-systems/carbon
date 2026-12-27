// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Auctions.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Auctions.S2C;

/// <summary>
/// One page of active listings (ADR-086 D8), as parallel columns: the reply to <see cref="ListAuctions"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ListAuctionsReply : PacketBase<ListAuctionsReply>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.ListAuctionsReply;

    /// <summary>Zero-based page.</summary>
    [SerializeOrder(0)]
    public ushort Page { get; set; }

    /// <summary>Listings matching the search.</summary>
    [SerializeOrder(1)]
    public int Total { get; set; }

    /// <summary>Listing id per entry.</summary>
    [SerializeOrder(2)]
    public ulong[] ListingIds { get; set; } = [];

    /// <summary>Price per entry.</summary>
    [SerializeOrder(3)]
    public long[] Prices { get; set; } = [];

    /// <summary>Seconds until expiry per entry.</summary>
    [SerializeOrder(4)]
    public int[] SecondsLeft { get; set; } = [];

    /// <summary>Seller per entry.</summary>
    [SerializeOrder(5)]
    public string[] SellerNames { get; set; } = [];

    /// <summary>1 when the listing is of the recipient's account.</summary>
    [SerializeOrder(6)]
    public byte[] Own { get; set; } = [];

    /// <summary>Item id per entry.</summary>
    [SerializeOrder(7)]
    public ushort[] ItemIds { get; set; } = [];

    /// <summary>Quantity per entry.</summary>
    [SerializeOrder(8)]
    public int[] Quantities { get; set; } = [];

    /// <summary>Durability per entry.</summary>
    [SerializeOrder(9)]
    public float[] Durabilities { get; set; } = [];

    /// <summary>Forge level per entry.</summary>
    [SerializeOrder(10)]
    public byte[] UpgradeLevels { get; set; } = [];

    /// <summary>Packed enchantment lines per entry.</summary>
    [SerializeOrder(11)]
    public ulong[] EnchantLines { get; set; } = [];

    /// <summary>Enchantment count per entry.</summary>
    [SerializeOrder(12)]
    public byte[] EnchantCounts { get; set; } = [];

    /// <summary>Socketed gems per entry (ADR-093).</summary>
    [SerializeOrder(13)]
    public ushort[] Sockets { get; set; } = [];
}
