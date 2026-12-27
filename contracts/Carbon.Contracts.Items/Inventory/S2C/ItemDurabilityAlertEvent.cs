// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Inventory.S2C;

/// <summary>
/// Server push to the owner of a worn item (ADR-035): the item is about to break, or it broke and was destroyed. The
/// matching <see cref="InventorySlotChangedEvent"/> carries the slot itself. Ids only: the client names the item and
/// localizes the text.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ItemDurabilityAlertEvent : PacketBase<ItemDurabilityAlertEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.ItemDurabilityAlertEvent;

    /// <summary>What happened to the item.</summary>
    [SerializeOrder(0)]
    public DurabilityAlertKind Kind { get; set; }

    /// <summary>Item archetype id.</summary>
    [SerializeOrder(1)]
    public ushort ItemId { get; set; }

    /// <summary>The item's enhancement level (<c>0..10</c>).</summary>
    [SerializeOrder(2)]
    public byte UpgradeLevel { get; set; }
}
