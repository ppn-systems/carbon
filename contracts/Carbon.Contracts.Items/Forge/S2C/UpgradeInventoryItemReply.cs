// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Forge.C2S;
using Carbon.Contracts.Items.Inventory.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Forge.S2C;

/// <summary>
/// Server reply to <see cref="UpgradeInventoryItem"/> (ADR-024, ADR-197): whether the series ran and, when it did, what
/// its attempts did and cost. The changed slots arrive as <see cref="InventorySlotChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class UpgradeInventoryItemReply : PacketBase<UpgradeInventoryItemReply>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.UpgradeInventoryItemReply;

    /// <summary><see cref="OpStatus.Ok"/> when at least one attempt ran (any outcome), otherwise why it was rejected (nothing spent).</summary>
    [SerializeOrder(0)]
    public OpStatus Status { get; set; }

    /// <summary>Item id that was enhanced (also set when it was destroyed).</summary>
    [SerializeOrder(1)]
    public ushort ItemId { get; set; }

    /// <summary>The rolled outcome of the last attempt (<see cref="EnhancementOutcome.None"/> when <see cref="Status"/> is not Ok).</summary>
    [SerializeOrder(2)]
    public EnhancementOutcome Outcome { get; set; }

    /// <summary>Level after the series (<c>0</c> when destroyed).</summary>
    [SerializeOrder(3)]
    public byte NewLevel { get; set; }

    /// <summary>Whether the last attempt spent a protection scroll.</summary>
    [SerializeOrder(4)]
    public bool ProtectionConsumed { get; set; }

    /// <summary>Attempts made.</summary>
    [SerializeOrder(5)]
    public byte Attempts { get; set; }

    /// <summary>Level before the series.</summary>
    [SerializeOrder(6)]
    public byte PreviousLevel { get; set; }

    /// <summary>Gold paid by all attempts.</summary>
    [SerializeOrder(7)]
    public long GoldSpent { get; set; }

    /// <summary>Protection scrolls spent by all attempts.</summary>
    [SerializeOrder(8)]
    public byte ScrollsSpent { get; set; }

    /// <summary>Why the series ended.</summary>
    [SerializeOrder(9)]
    public SeriesStop Stop { get; set; }

    /// <summary>Item ids of the materials all attempts spent.</summary>
    [SerializeOrder(10)]
    public ushort[] MaterialIds { get; set; } = [];

    /// <summary>How many of each of <see cref="MaterialIds"/> was spent.</summary>
    [SerializeOrder(11)]
    public ushort[] MaterialCounts { get; set; } = [];
}
