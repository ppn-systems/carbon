// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Carbon.Contracts.Common.Items;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Items.Exchange;

/// <summary>One item line of an offer in a trade between players.</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct TradeLineWire
{
    /// <summary>Bag slot of the line in its owner's bag.</summary>
    [SerializeOrder(0)]
    public ushort BagSlot { get; set; }

    /// <summary>The item.</summary>
    [SerializeOrder(1)]
    public ItemStackWire Stack { get; set; }
}
