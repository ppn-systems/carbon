// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Adventures.Towers;

/// <summary>The reward of one tower milestone (ADR-095).</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct TowerRewardWire
{
    /// <summary>Gold paid.</summary>
    [SerializeOrder(0)]
    public int Gold { get; set; }

    /// <summary>First item, 0 for none.</summary>
    [SerializeOrder(1)]
    public ushort FirstItemId { get; set; }

    /// <summary>Stack size of the first item.</summary>
    [SerializeOrder(2)]
    public ushort FirstItemCount { get; set; }

    /// <summary>Second item, 0 for none.</summary>
    [SerializeOrder(3)]
    public ushort SecondItemId { get; set; }

    /// <summary>Stack size of the second item.</summary>
    [SerializeOrder(4)]
    public ushort SecondItemCount { get; set; }
}
