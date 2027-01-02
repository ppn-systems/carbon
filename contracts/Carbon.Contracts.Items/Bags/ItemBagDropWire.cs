// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Items.Bags;

/// <summary>One thing that came out of a bag (ADR-230 D7).</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct ItemBagDropWire
{
    /// <summary>Item archetype id.</summary>
    [SerializeOrder(0)]
    public ushort ItemId { get; set; }

    /// <summary>How many came out.</summary>
    [SerializeOrder(1)]
    public ushort Count { get; set; }
}
