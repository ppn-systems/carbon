// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Inventory.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Inventory.S2C;

/// <summary>
/// Streamed inventory slot item answered by <see cref="InventoryRequest"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class InventorySlotItem : PacketBase<InventorySlotItem>, IPacketStaticOpcode, IPacketStreamable, IPacketStreamTerminator
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.InventorySlotItem;

    /// <inheritdoc/>
    [SerializeOrder(0)]
    public bool IsEndOfStream { get; set; }

    /// <inheritdoc/>
    [SerializeOrder(1)]
    public bool IsTerminator { get; set; }

    /// <summary>Zero-based inventory slot index.</summary>
    [SerializeOrder(2)]
    public ushort SlotIndex { get; set; }

    /// <summary>Item archetype ID (0 when empty).</summary>
    [SerializeOrder(3)]
    public ushort ItemId { get; set; }

    /// <summary>Stack count.</summary>
    [SerializeOrder(4)]
    public int Count { get; set; }

    /// <summary>Remaining item durability.</summary>
    [SerializeOrder(5)]
    public float Durability { get; set; }

    /// <summary>Item enhancement level (<c>0..10</c>).</summary>
    [SerializeOrder(6)]
    public byte UpgradeLevel { get; set; }

    /// <summary>Seconds until the stack spoils (ADR-016); <c>0</c> when not perishable.</summary>
    [SerializeOrder(7)]
    public float FreshnessSeconds { get; set; }

    /// <summary>Enchant lines (ADR-052): up to 4 × (enchant id, rank) packed little endian, line <c>i</c> in bytes <c>2i..2i+1</c>.</summary>
    [SerializeOrder(8)]
    public ulong EnchantLines { get; set; }

    /// <summary>Enchants ever applied to the item (drives the rising enchant cost, ADR-052).</summary>
    [SerializeOrder(9)]
    public byte EnchantCount { get; set; }

    /// <summary>The gems set in the item (ADR-093 D6): one gem code per byte, socket 0 low; 0 = empty.</summary>
    [SerializeOrder(10)]
    public ushort Sockets { get; set; }
}
