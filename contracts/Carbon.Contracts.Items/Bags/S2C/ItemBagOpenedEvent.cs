// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Bags.S2C;

/// <summary>
/// What came out of a bag the player opened (ADR-230 D7), sent once to the player who opened it, after the slots that
/// changed. The contents are already in their bag: this only lets the client picture the draw.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ItemBagOpenedEvent : PacketBase<ItemBagOpenedEvent>, IPacketStaticOpcode
{
    /// <summary>Most things one bag gives.</summary>
    public const int MaxDrops = 8;

    /// <summary>Most other things sent as pictures.</summary>
    public const int MaxPassing = 8;

    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.ItemBagOpenedEvent;

    /// <summary>The bag that was opened.</summary>
    [SerializeOrder(0)]
    public ushort BagItemId { get; set; }

    /// <summary>What came out.</summary>
    [SerializeOrder(1)]
    public ItemBagDropWire[] Drops { get; set; } = [];

    /// <summary>Other things the same bag can hold, as pictures to roll past; never how likely one is.</summary>
    [SerializeOrder(2)]
    public ushort[] Passing { get; set; } = [];
}
