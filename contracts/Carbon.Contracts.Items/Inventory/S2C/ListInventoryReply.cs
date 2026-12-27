// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Items.Inventory.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Inventory.S2C;

/// <summary>
/// Streamed inventory slot item answered by <see cref="ListInventory"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ListInventoryReply : PacketBase<ListInventoryReply>, IPacketStaticOpcode, IPacketStreamable, IPacketStreamTerminator
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.ListInventoryReply;

    /// <inheritdoc/>
    [SerializeOrder(0)]
    public bool IsEndOfStream { get; set; }

    /// <inheritdoc/>
    [SerializeOrder(1)]
    public bool IsTerminator { get; set; }

    /// <summary>The slot and what lies in it.</summary>
    [SerializeOrder(2)]
    public ItemSlotWire Slot { get; set; }
}
