// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Adventures.Towers;

/// <summary>One item stack the tower paid, keeps or can pay.</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct TowerItemWire
{
    /// <summary>Item.</summary>
    [SerializeOrder(0)]
    public ushort ItemId { get; set; }

    /// <summary>Stack size, 0 where only the item is named.</summary>
    [SerializeOrder(1)]
    public ushort Count { get; set; }
}
