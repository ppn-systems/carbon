// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Items.Forge;

/// <summary>How much of one material a series of forge attempts spent (ADR-197).</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct SpentMaterialWire
{
    /// <summary>Item archetype id of the material.</summary>
    [SerializeOrder(0)]
    public ushort ItemId { get; set; }

    /// <summary>How many were spent.</summary>
    [SerializeOrder(1)]
    public ushort Quantity { get; set; }
}
