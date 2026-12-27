// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Items;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Storage.S2C;

/// <summary>
/// The contents of one storage chest (ADR-072), pushed to players watching it when opened and on every transfer.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ChestChangedEvent : PacketBase<ChestChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.ChestChangedEvent;

    /// <summary><see cref="OpStatus.Ok"/>, or why the request this answers was refused.</summary>
    [SerializeOrder(0)]
    public OpStatus Status { get; set; }

    /// <summary>World tile X of the chest.</summary>
    [SerializeOrder(1)]
    public int TileX { get; set; }

    /// <summary>World tile Y of the chest.</summary>
    [SerializeOrder(2)]
    public int TileY { get; set; }

    /// <summary>Total slot count of the chest (18 for <c>WoodChest</c>).</summary>
    [SerializeOrder(3)]
    public byte Capacity { get; set; }

    /// <summary>The occupied slots.</summary>
    [SerializeOrder(4)]
    public ItemSlotWire[] Slots { get; set; } = [];
}
