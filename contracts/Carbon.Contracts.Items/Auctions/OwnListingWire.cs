// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Carbon.Contracts.Common.Items;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Items.Auctions;

/// <summary>One active listing of the recipient.</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct OwnListingWire
{
    /// <summary>Listing id.</summary>
    [SerializeOrder(0)]
    public ulong ListingId { get; set; }

    /// <summary>Price.</summary>
    [SerializeOrder(1)]
    public long Price { get; set; }

    /// <summary>Seconds until expiry.</summary>
    [SerializeOrder(2)]
    public int SecondsLeft { get; set; }

    /// <summary>The item.</summary>
    [SerializeOrder(3)]
    public ItemStackWire Stack { get; set; }
}
