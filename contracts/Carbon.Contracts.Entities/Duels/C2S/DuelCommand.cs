// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Duels.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Duels.C2S;

/// <summary>
/// Client invites a player to a duel, answers an invitation or forfeits (ADR-084). The server answers with
/// <see cref="DuelChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class DuelCommand : PacketBase<DuelCommand>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.DuelCommand;

    /// <summary>What to do.</summary>
    [SerializeOrder(0)]
    public DuelAction Action { get; set; }

    /// <summary>Network id of the other player; ignored by <see cref="DuelAction.Forfeit"/>.</summary>
    [SerializeOrder(1)]
    public ulong TargetNetworkId { get; set; }
}
