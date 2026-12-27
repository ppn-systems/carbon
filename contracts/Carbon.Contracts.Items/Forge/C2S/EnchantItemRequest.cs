// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Forge.C2S;

/// <summary>
/// Client asks to use the Enchanting panel at a forge on ONE item (ADR-052): add one random line with an Enchanting
/// Scroll, remove a chosen line with a Cleansing Scroll, or re-roll a chosen line's rank with a Reroll Scroll. The server
/// checks the forge, the scroll, the line cap, the budgets and the gold, spends them atomically, rolls, and answers with
/// <see cref="EnchantItemResult"/>. The request carries no price and never chooses the outcome.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class EnchantItemRequest : PacketBase<EnchantItemRequest>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.EnchantItemRequest;

    /// <summary>Inventory slot of the item (bag or equipped).</summary>
    [SerializeOrder(0)]
    public ushort SlotIndex { get; set; }

    /// <summary>Item id the client saw in the slot; a different item in the slot rejects the request.</summary>
    [SerializeOrder(1)]
    public ushort ExpectedItemId { get; set; }

    /// <summary>What to do.</summary>
    [SerializeOrder(2)]
    public EnchantAction Action { get; set; }

    /// <summary>Item id of the scroll to spend (taken from the bag).</summary>
    [SerializeOrder(3)]
    public ushort ScrollItemId { get; set; }

    /// <summary>The line a cleanse or reroll targets (<c>0..3</c>); ignored by an enchant.</summary>
    [SerializeOrder(4)]
    public byte LineIndex { get; set; }
}
