// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Rifts.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Rifts.C2S;

/// <summary>
/// Client offers its party a rift of one tier (ADR-106). Answered with <see cref="RiftChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class OpenRift : PacketBase<OpenRift>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.OpenRift;

    /// <summary>Network id of the Rift Keeper stood beside.</summary>
    [SerializeOrder(0)]
    public ulong NpcNetworkId { get; set; }

    /// <summary>Tier of the rift.</summary>
    [SerializeOrder(1)]
    public byte Tier { get; set; }
}
