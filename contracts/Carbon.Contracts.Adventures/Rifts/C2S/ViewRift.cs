// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Rifts.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Rifts.C2S;

/// <summary>
/// Client asks the Rift Keeper for its record and offer (ADR-106). Answered with <see cref="RiftChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ViewRift : PacketBase<ViewRift>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.ViewRift;

    /// <summary>Network id of the Rift Keeper stood beside.</summary>
    [SerializeOrder(0)]
    public ulong NpcNetworkId { get; set; }
}
