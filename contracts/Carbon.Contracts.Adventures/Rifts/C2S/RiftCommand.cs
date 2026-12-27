// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Rifts.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Rifts.C2S;

/// <summary>Client asks about, opens, answers or leaves a rift (ADR-106 D8). Answered with <see cref="RiftChangedEvent"/>.</summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class RiftCommand : PacketBase<RiftCommand>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.RiftCommand;

    /// <summary>What is asked.</summary>
    [SerializeOrder(0)]
    public RiftAction Action { get; set; }

    /// <summary>Network id of the nearby Rift Keeper (<see cref="RiftAction.Query"/> and <see cref="RiftAction.Open"/>).</summary>
    [SerializeOrder(1)]
    public ulong NpcNetworkId { get; set; }

    /// <summary>Tier to open.</summary>
    [SerializeOrder(2)]
    public byte Tier { get; set; }
}
