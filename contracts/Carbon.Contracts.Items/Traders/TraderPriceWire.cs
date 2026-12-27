// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Items.Traders;

/// <summary>What a trader pays for one item the player carries.</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct TraderPriceWire
{
    /// <summary>Item archetype id.</summary>
    [SerializeOrder(0)]
    public ushort ItemId { get; set; }

    /// <summary>Gold for one.</summary>
    [SerializeOrder(1)]
    public int UnitPrice { get; set; }
}
