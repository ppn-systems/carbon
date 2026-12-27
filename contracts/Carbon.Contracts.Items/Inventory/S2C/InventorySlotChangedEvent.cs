// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Inventory.S2C;

/// <summary>
/// Unilateral server push updating one inventory slot on the owning client.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class InventorySlotChangedEvent : PacketBase<InventorySlotChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.InventorySlotChangedEvent;

    /// <summary>Zero-based inventory slot index.</summary>
    [SerializeOrder(0)]
    public ushort SlotIndex { get; set; }

    /// <summary>Item archetype ID (0 when cleared).</summary>
    [SerializeOrder(1)]
    public ushort ItemId { get; set; }

    /// <summary>Updated stack count.</summary>
    [SerializeOrder(2)]
    public int Count { get; set; }

    /// <summary>Updated item durability.</summary>
    [SerializeOrder(3)]
    public float Durability { get; set; }

    /// <summary>Updated item enhancement level (<c>0..10</c>).</summary>
    [SerializeOrder(4)]
    public byte UpgradeLevel { get; set; }

    /// <summary>Seconds until the stack spoils (ADR-016); <c>0</c> when not perishable.</summary>
    [SerializeOrder(5)]
    public float FreshnessSeconds { get; set; }

    /// <summary>Enchant lines (ADR-052): up to 4 × (enchant id, rank) packed little endian, line <c>i</c> in bytes <c>2i..2i+1</c>.</summary>
    [SerializeOrder(6)]
    public ulong EnchantLines { get; set; }

    /// <summary>Enchants ever applied to the item (drives the rising enchant cost, ADR-052).</summary>
    [SerializeOrder(7)]
    public byte EnchantCount { get; set; }

    /// <summary>The gems set in the item (ADR-093 D6): one gem code per byte, socket 0 low; 0 = empty.</summary>
    [SerializeOrder(8)]
    public ushort Sockets { get; set; }
}
