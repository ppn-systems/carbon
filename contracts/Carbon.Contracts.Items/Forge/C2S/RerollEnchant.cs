// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Forge.C2S;

/// <summary>
/// Client rolls the rank of one enchantment line again with a reroll scroll at a forge (ADR-052). Answered with one <see cref="EnchantItemReply"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class RerollEnchant : PacketBase<RerollEnchant>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.RerollEnchant;

    /// <summary>Slot of the item, bag or worn.</summary>
    [SerializeOrder(0)]
    public ushort SlotIndex { get; set; }

    /// <summary>Item the panel showed in the slot; another item refuses.</summary>
    [SerializeOrder(1)]
    public ushort ExpectedItemId { get; set; }

    /// <summary>Scroll to spend.</summary>
    [SerializeOrder(2)]
    public ushort ScrollItemId { get; set; }

    /// <summary>The line.</summary>
    [SerializeOrder(3)]
    public byte LineIndex { get; set; }
}
