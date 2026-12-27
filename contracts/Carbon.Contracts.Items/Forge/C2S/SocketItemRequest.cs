// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Inventory.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Forge.C2S;

/// <summary>
/// Client asks for one socket action at a forge (ADR-093, ADR-099 D1): insert or remove a gem, cut a rough gem or
/// combine gems. The server checks the forge, the slots, the room and the gold, and answers with a
/// <c>MutationResultEvent</c>; the changed slots follow as <see cref="InventorySlotChangedEvent"/>. The request carries no
/// price and never chooses the cut gem.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SocketItemRequest : PacketBase<SocketItemRequest>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.SocketItemRequest;

    /// <summary>What to do.</summary>
    [SerializeOrder(0)]
    public SocketAction Action { get; set; }

    /// <summary>The item to socket or unsocket (bag or equipped), or the bag slot of the rough gem or gem.</summary>
    [SerializeOrder(1)]
    public ushort SlotIndex { get; set; }

    /// <summary>Socket of an insert or removal.</summary>
    [SerializeOrder(2)]
    public byte SocketIndex { get; set; }

    /// <summary>Bag slot of the gem an insert takes.</summary>
    [SerializeOrder(3)]
    public ushort GemSlotIndex { get; set; }
}
