// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Items.Traders;

/// <summary>One stock slot of a trader (ADR-025).</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct TraderOfferWire
{
    /// <summary>Item archetype id.</summary>
    [SerializeOrder(0)]
    public ushort ItemId { get; set; }

    /// <summary>Price of one, for this player's level.</summary>
    [SerializeOrder(1)]
    public int UnitPrice { get; set; }

    /// <summary>Units stocked this epoch.</summary>
    [SerializeOrder(2)]
    public ushort Stocked { get; set; }

    /// <summary>Units still for sale.</summary>
    [SerializeOrder(3)]
    public ushort Remaining { get; set; }
}
