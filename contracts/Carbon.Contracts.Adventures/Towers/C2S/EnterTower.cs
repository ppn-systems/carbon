// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Towers.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Towers.C2S;

/// <summary>
/// Client starts a tower run (ADR-095 D7). Answered with <see cref="TowerChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class EnterTower : PacketBase<EnterTower>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.EnterTower;

    /// <summary>Network id of the Tower Keeper stood beside.</summary>
    [SerializeOrder(0)]
    public ulong NpcNetworkId { get; set; }

    /// <summary>Floor to start on.</summary>
    [SerializeOrder(1)]
    public ushort Floor { get; set; }
}
