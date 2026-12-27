// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Forge.C2S;
using Carbon.Contracts.Items.Inventory.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Forge.S2C;

/// <summary>
/// Server reply to <see cref="UpgradeInventoryItem"/> (ADR-024): whether the attempt ran and, when it did, the
/// server-rolled outcome and the item's level afterwards. The changed slots arrive as <see cref="InventorySlotChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class UpgradeInventoryItemReply : PacketBase<UpgradeInventoryItemReply>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.UpgradeInventoryItemReply;

    /// <summary><see cref="OpStatus.Ok"/> when the attempt ran (any outcome), otherwise why it was rejected (nothing spent).</summary>
    [SerializeOrder(0)]
    public OpStatus Status { get; set; }

    /// <summary>Item id that was enhanced (also set when it was destroyed).</summary>
    [SerializeOrder(1)]
    public ushort ItemId { get; set; }

    /// <summary>The rolled outcome (<see cref="EnhancementOutcome.None"/> when <see cref="Status"/> is not Ok).</summary>
    [SerializeOrder(2)]
    public EnhancementOutcome Outcome { get; set; }

    /// <summary>Level after the attempt (<c>0</c> when destroyed).</summary>
    [SerializeOrder(3)]
    public byte NewLevel { get; set; }

    /// <summary>Whether a protection scroll was spent and changed the outcome or guarded it.</summary>
    [SerializeOrder(4)]
    public bool ProtectionConsumed { get; set; }
}
