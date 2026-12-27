// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Common.Items;

/// <summary>One stack of an item, as mail, auctions, trades and containers carry it. The default is an empty stack.</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct ItemStackWire
{
    /// <summary>Item archetype id; 0 when empty.</summary>
    [SerializeOrder(0)]
    public ushort ItemId { get; set; }

    /// <summary>How many.</summary>
    [SerializeOrder(1)]
    public int Quantity { get; set; }

    /// <summary>Remaining durability.</summary>
    [SerializeOrder(2)]
    public float Durability { get; set; }

    /// <summary>Forge level (<c>0..10</c>).</summary>
    [SerializeOrder(3)]
    public byte UpgradeLevel { get; set; }

    /// <summary>Enchant lines (ADR-052): up to 4 × (enchant id, rank) packed little endian, line <c>i</c> in bytes <c>2i..2i+1</c>.</summary>
    [SerializeOrder(4)]
    public ulong EnchantLines { get; set; }

    /// <summary>Enchants ever applied to the item (ADR-052).</summary>
    [SerializeOrder(5)]
    public byte EnchantCount { get; set; }

    /// <summary>The gems set in the item (ADR-093 D6): one gem code per byte, socket 0 low; 0 = empty.</summary>
    [SerializeOrder(6)]
    public ushort Sockets { get; set; }
}
