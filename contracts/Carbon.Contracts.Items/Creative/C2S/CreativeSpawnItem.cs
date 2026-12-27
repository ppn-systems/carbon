// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Creative.C2S;

/// <summary>
/// Client request to spawn, assign, or clear inventory items while in Creative Mode (ADR-078).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class CreativeSpawnItem : PacketBase<CreativeSpawnItem>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.CreativeSpawnItem;

    /// <summary>Catalog item identifier (<c>0</c> clears when <see cref="Operation"/> is <see cref="CreativeInventoryOp.SetSlot"/>).</summary>
    [SerializeOrder(0)]
    public ushort ItemId { get; set; }

    /// <summary>Requested item quantity (clamped server-side to the item's <c>MaxStack</c>).</summary>
    [SerializeOrder(1)]
    public ushort Quantity { get; set; }

    /// <summary>Target inventory slot index (<c>0..41</c>) used by <see cref="CreativeInventoryOp.SetSlot"/>.</summary>
    [SerializeOrder(2)]
    public ushort TargetSlot { get; set; }

    /// <summary>Creative inventory operation kind.</summary>
    [SerializeOrder(3)]
    public CreativeInventoryOp Operation { get; set; }
}
