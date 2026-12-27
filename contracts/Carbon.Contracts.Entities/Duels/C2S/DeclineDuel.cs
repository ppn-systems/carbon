// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Duels.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Duels.C2S;

/// <summary>
/// Declines a waiting invitation (ADR-084). The server answers with a <see cref="DuelChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class DeclineDuel : PacketBase<DeclineDuel>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.DeclineDuel;

    /// <summary>Network id of the player who challenged.</summary>
    [SerializeOrder(0)]
    public ulong TargetNetworkId { get; set; }
}
