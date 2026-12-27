// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Towers.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Towers.C2S;

/// <summary>
/// Client asks the Tower Keeper for its progress and the rewards (ADR-095 D7). Answered with <see cref="TowerChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ViewTower : PacketBase<ViewTower>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.ViewTower;

    /// <summary>Network id of the Tower Keeper stood beside.</summary>
    [SerializeOrder(0)]
    public ulong NpcNetworkId { get; set; }
}
