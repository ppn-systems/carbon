// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Forge.C2S;
using Carbon.Contracts.Items.Inventory.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Forge.S2C;

/// <summary>
/// Server reply to <see cref="EnchantItemRequest"/> (ADR-052). The changed item, the spent scroll and the wallet
/// arrive first as <see cref="InventorySlotChangedEvent"/> and the wallet sync; this names the line that changed so the panel
/// can play its result. On a refusal nothing was spent.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class EnchantItemReply : PacketBase<EnchantItemReply>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.EnchantItemReply;

    /// <summary><see cref="OpStatus.Ok"/> when the action ran, otherwise the queue or world status.</summary>
    [SerializeOrder(0)]
    public OpStatus Status { get; set; }

    /// <summary>Why the action was refused (<see cref="EnchantError.None"/> on success).</summary>
    [SerializeOrder(1)]
    public EnchantError Error { get; set; }

    /// <summary>The slot the request named.</summary>
    [SerializeOrder(2)]
    public ushort SlotIndex { get; set; }

    /// <summary>The action that ran.</summary>
    [SerializeOrder(3)]
    public EnchantAction Action { get; set; }

    /// <summary>The line added, removed or re-rolled.</summary>
    [SerializeOrder(4)]
    public byte LineIndex { get; set; }

    /// <summary>The line's enchant id (<c>enchantments.json</c> <c>numericId</c>).</summary>
    [SerializeOrder(5)]
    public byte EnchantId { get; set; }

    /// <summary>The line's rank afterwards (<c>1..5</c>; 0 after a cleanse or on failure).</summary>
    [SerializeOrder(6)]
    public byte Rank { get; set; }
}
