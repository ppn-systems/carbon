// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Towers.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Towers.C2S;

/// <summary>
/// Client claims the reward of a milestone floor (ADR-095 D7). Answered with <see cref="TowerChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ClaimTowerReward : PacketBase<ClaimTowerReward>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.ClaimTowerReward;

    /// <summary>Network id of the Tower Keeper stood beside.</summary>
    [SerializeOrder(0)]
    public ulong NpcNetworkId { get; set; }

    /// <summary>Milestone floor to claim.</summary>
    [SerializeOrder(1)]
    public byte Floor { get; set; }
}
