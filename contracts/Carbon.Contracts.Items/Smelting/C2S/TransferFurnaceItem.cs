// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Contracts.Items.Smelting.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Smelting.C2S;

/// <summary>
/// Client moves items between its bag and a furnace slot (ADR-053). <see cref="Take"/> false puts up to
/// <see cref="Quantity"/> of bag slot <see cref="BagSlot"/> into <see cref="Slot"/> (only a smeltable item goes in
/// <see cref="FurnaceSlot.Input"/>, only fuel in <see cref="FurnaceSlot.Fuel"/>, nothing in
/// <see cref="FurnaceSlot.Output"/>); <see cref="Take"/> true moves up to <see cref="Quantity"/> (0 = all) of
/// <see cref="Slot"/> into the bag. The server answers with <see cref="FurnaceChangedEvent"/>; the bag slots arrive as
/// <see cref="InventorySlotChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class TransferFurnaceItem : PacketBase<TransferFurnaceItem>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.TransferFurnaceItem;

    /// <summary>World tile X of the furnace.</summary>
    [SerializeOrder(0)]
    public int TileX { get; set; }

    /// <summary>World tile Y of the furnace.</summary>
    [SerializeOrder(1)]
    public int TileY { get; set; }

    /// <summary>The furnace slot.</summary>
    [SerializeOrder(2)]
    public FurnaceSlot Slot { get; set; }

    /// <summary><see langword="true"/> to take from the furnace, <see langword="false"/> to put into it.</summary>
    [SerializeOrder(3)]
    public bool Take { get; set; }

    /// <summary>The bag slot to put from (ignored when taking: taken items go to the first free bag space).</summary>
    [SerializeOrder(4)]
    public ushort BagSlot { get; set; }

    /// <summary>Units to move; 0 moves the whole stack.</summary>
    [SerializeOrder(5)]
    public ushort Quantity { get; set; }

    /// <summary>Item id the client saw in the source slot; a different item there rejects the request.</summary>
    [SerializeOrder(6)]
    public ushort ExpectedItemId { get; set; }
}
