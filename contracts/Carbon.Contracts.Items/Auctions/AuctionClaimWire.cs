// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Carbon.Contracts.Common.Items;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Items.Auctions;

/// <summary>One entry of the recipient's claim box: gold or an item.</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct AuctionClaimWire
{
    /// <summary>The listing it came from.</summary>
    [SerializeOrder(0)]
    public ulong ListingId { get; set; }

    /// <summary>The gold to claim; 0 for an item claim.</summary>
    [SerializeOrder(1)]
    public long Gold { get; set; }

    /// <summary>The item to claim; empty for a gold claim.</summary>
    [SerializeOrder(2)]
    public ItemStackWire Stack { get; set; }
}
