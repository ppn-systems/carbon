// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Items.Storage;

/// <summary>What the chests in reach hold of one item (ADR-123).</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct NearbyItemWire
{
    /// <summary>Item archetype id.</summary>
    [SerializeOrder(0)]
    public ushort ItemId { get; set; }

    /// <summary>Total quantity.</summary>
    [SerializeOrder(1)]
    public int Total { get; set; }
}
