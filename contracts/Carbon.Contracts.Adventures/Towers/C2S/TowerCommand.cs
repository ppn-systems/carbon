// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Towers.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Towers.C2S;

/// <summary>
/// Client asks to query, enter, leave or claim from the challenge tower (ADR-095 D7). Sent from the tower window or the
/// run display, and answered with <see cref="TowerChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class TowerCommand : PacketBase<TowerCommand>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.TowerCommand;

    /// <summary>What is asked.</summary>
    [SerializeOrder(0)]
    public TowerAction Action { get; set; }

    /// <summary>Network id of the nearby Tower Keeper (ignored by <see cref="TowerAction.Leave"/>).</summary>
    [SerializeOrder(1)]
    public ulong NpcNetworkId { get; set; }

    /// <summary>Floor to start on, or milestone floor to claim.</summary>
    [SerializeOrder(2)]
    public byte Floor { get; set; }
}
