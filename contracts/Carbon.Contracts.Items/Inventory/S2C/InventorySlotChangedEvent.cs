// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Items;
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

    /// <summary>The slot and what lies in it.</summary>
    [SerializeOrder(0)]
    public ItemSlotWire Slot { get; set; }
}
