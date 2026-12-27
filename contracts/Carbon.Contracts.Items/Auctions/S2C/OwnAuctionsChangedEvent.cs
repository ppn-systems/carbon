// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Auctions.S2C;

/// <summary>
/// The recipient's listings and claim box, and the house terms (ADR-086 D3, D4, D6). Sent after a query and after every
/// change. Entries are the own listings first (<see cref="ListingCount"/> of them), then the claims.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class OwnAuctionsChangedEvent : PacketBase<OwnAuctionsChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.OwnAuctionsChangedEvent;

    /// <summary>Listing fee.</summary>
    [SerializeOrder(0)]
    public byte FeePercent { get; set; }

    /// <summary>Tax on a sale.</summary>
    [SerializeOrder(1)]
    public byte TaxPercent { get; set; }

    /// <summary>Lowest listing fee.</summary>
    [SerializeOrder(2)]
    public long MinFee { get; set; }

    /// <summary>Lowest price.</summary>
    [SerializeOrder(3)]
    public long MinPrice { get; set; }

    /// <summary>Highest price.</summary>
    [SerializeOrder(4)]
    public long MaxPrice { get; set; }

    /// <summary>Listings one character may have.</summary>
    [SerializeOrder(5)]
    public byte MaxListings { get; set; }

    /// <summary>How many entries are listings.</summary>
    [SerializeOrder(6)]
    public byte ListingCount { get; set; }

    /// <summary>Listing or claim id per entry.</summary>
    [SerializeOrder(7)]
    public ulong[] Ids { get; set; } = [];

    /// <summary>Listing price, or the gold of a gold claim (0 for an item claim).</summary>
    [SerializeOrder(8)]
    public long[] Gold { get; set; } = [];

    /// <summary>Seconds until expiry of a listing; 0 for a claim.</summary>
    [SerializeOrder(9)]
    public int[] SecondsLeft { get; set; } = [];

    /// <summary>Item id per entry.</summary>
    [SerializeOrder(10)]
    public ushort[] ItemIds { get; set; } = [];

    /// <summary>Quantity per entry.</summary>
    [SerializeOrder(11)]
    public int[] Quantities { get; set; } = [];

    /// <summary>Durability per entry.</summary>
    [SerializeOrder(12)]
    public float[] Durabilities { get; set; } = [];

    /// <summary>Forge level per entry.</summary>
    [SerializeOrder(13)]
    public byte[] UpgradeLevels { get; set; } = [];

    /// <summary>Packed enchantment lines per entry.</summary>
    [SerializeOrder(14)]
    public ulong[] EnchantLines { get; set; } = [];

    /// <summary>Enchantment count per entry.</summary>
    [SerializeOrder(15)]
    public byte[] EnchantCounts { get; set; } = [];

    /// <summary>Socketed gems per entry (ADR-093).</summary>
    [SerializeOrder(16)]
    public ushort[] Sockets { get; set; } = [];
}
