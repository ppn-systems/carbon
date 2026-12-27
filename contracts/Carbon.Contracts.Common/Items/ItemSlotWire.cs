// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Common.Items;

/// <summary>One slot of a bag, chest or vault and what lies in it.</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct ItemSlotWire
{
    /// <summary>Zero-based slot index in its container.</summary>
    [SerializeOrder(0)]
    public ushort SlotIndex { get; set; }

    /// <summary>The stack in the slot.</summary>
    [SerializeOrder(1)]
    public ItemStackWire Stack { get; set; }

    /// <summary>Seconds until the stack spoils (ADR-016); <c>0</c> when not perishable.</summary>
    [SerializeOrder(2)]
    public float FreshnessSeconds { get; set; }
}
