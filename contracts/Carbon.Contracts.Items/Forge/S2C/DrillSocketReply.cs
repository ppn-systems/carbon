// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Forge.C2S;
using Carbon.Contracts.Items.Inventory.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Forge.S2C;

/// <summary>
/// Server reply to <see cref="DrillSocket"/> (ADR-197): whether the series ran and, when it did, what its attempts did and
/// cost. The changed slots arrive as <see cref="InventorySlotChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class DrillSocketReply : PacketBase<DrillSocketReply>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.DrillSocketReply;

    /// <summary><see cref="OpStatus.Ok"/> when at least one attempt ran, otherwise why it was rejected (nothing spent).</summary>
    [SerializeOrder(0)]
    public OpStatus Status { get; set; }

    /// <summary>Item id that was drilled.</summary>
    [SerializeOrder(1)]
    public ushort ItemId { get; set; }

    /// <summary>The socket the series worked on.</summary>
    [SerializeOrder(2)]
    public byte Socket { get; set; }

    /// <summary>Attempts made; each took one drill bit.</summary>
    [SerializeOrder(3)]
    public byte Attempts { get; set; }

    /// <summary>Gold paid by all attempts.</summary>
    [SerializeOrder(4)]
    public long GoldSpent { get; set; }

    /// <summary>Why the series ended; <see cref="SeriesStop.Reached"/> means the socket opened.</summary>
    [SerializeOrder(5)]
    public SeriesStop Stop { get; set; }
}
