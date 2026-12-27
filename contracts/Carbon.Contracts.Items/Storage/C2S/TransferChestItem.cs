// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Contracts.Items.Storage.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Storage.C2S;

/// <summary>
/// Client moves items between its bag and a chest slot (ADR-072). <see cref="Take"/> <see langword="false"/> puts up to
/// <see cref="Quantity"/> (0 = whole stack) of bag slot <see cref="BagSlot"/> into <see cref="ChestSlot"/> (or
/// <c>byte.MaxValue</c> to auto-stack / place in the first empty slot); <see cref="Take"/> <see langword="true"/> moves
/// up to <see cref="Quantity"/> of <see cref="ChestSlot"/> into <see cref="BagSlot"/> (or <c>ushort.MaxValue</c> for the
/// first free bag space). Answered with <see cref="ChestChangedEvent"/> and <see cref="InventorySlotChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class TransferChestItem : PacketBase<TransferChestItem>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.TransferChestItem;

    /// <summary>World tile X of the chest.</summary>
    [SerializeOrder(0)]
    public int TileX { get; set; }

    /// <summary>World tile Y of the chest.</summary>
    [SerializeOrder(1)]
    public int TileY { get; set; }

    /// <summary>Zero-based chest slot index (<c>0..17</c>), or <see cref="byte.MaxValue"/> to auto-place on put.</summary>
    [SerializeOrder(2)]
    public byte ChestSlot { get; set; }

    /// <summary><see langword="true"/> to take from the chest into the bag; <see langword="false"/> to put from the bag into the chest.</summary>
    [SerializeOrder(3)]
    public bool Take { get; set; }

    /// <summary>Zero-based bag slot index (<c>0..35</c>), or <see cref="ushort.MaxValue"/> for the first free bag space when taking.</summary>
    [SerializeOrder(4)]
    public ushort BagSlot { get; set; }

    /// <summary>Units to move; 0 moves the whole stack.</summary>
    [SerializeOrder(5)]
    public ushort Quantity { get; set; }

    /// <summary>Item id the client saw in the source slot; a different item there rejects the request.</summary>
    [SerializeOrder(6)]
    public ushort ExpectedItemId { get; set; }
}
