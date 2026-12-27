// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Items.Auctions.S2C;
using Carbon.Contracts.Items.Inventory;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Auctions.C2S;

/// <summary>
/// Asks for one page of listings (ADR-086 D8). Answered by <see cref="ListAuctionsReply"/> and an
/// <see cref="OwnAuctionsReply"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ListAuctions : PacketBase<ListAuctions>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Most items a name search matches.</summary>
    public const int MaxItemIds = AuctionLimits.MaxSearchItemIds;

    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.ListAuctions;

    /// <summary>Zero-based page.</summary>
    [SerializeOrder(0)]
    public ushort Page { get; set; }

    /// <summary>Item category, or <see cref="ItemCategory.None"/> for every category.</summary>
    [SerializeOrder(1)]
    public ItemCategory Category { get; set; }

    /// <summary>Item tier (<c>items.json</c>), or <see cref="AuctionLimits.Any"/>.</summary>
    [SerializeOrder(2)]
    public byte Tier { get; set; }

    /// <summary>Order.</summary>
    [SerializeOrder(3)]
    public AuctionSort Sort { get; set; }

    /// <summary>Items the name search matched; empty means no name search.</summary>
    [SerializeOrder(4)]
    public ushort[] ItemIds { get; set; } = [];

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Count(this.ItemIds, MaxItemIds);
        failureReason = fits ? null : "ListAuctions is out of its bounds.";
        return fits;
    }
}
