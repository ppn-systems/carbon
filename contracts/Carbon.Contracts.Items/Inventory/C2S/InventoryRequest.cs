// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Inventory.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Inventory.C2S;

/// <summary>
/// Client request to stream all occupied inventory slots of the active character.
/// Server streams <see cref="InventorySlotItem"/> ending with a terminator frame.
/// </summary>
[Packet]
[PacketIdempotent]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class InventoryRequest : PacketBase<InventoryRequest>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.InventoryRequest;
}
