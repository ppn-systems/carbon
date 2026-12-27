// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Seasons.C2S;

/// <summary>
/// The client trades event tokens at the festival keeper (ADR-109 D3). The server answers with a
/// <c>MutationResultEvent</c> and sends the changed bag slots.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ExchangeSeasonTokens : PacketBase<ExchangeSeasonTokens>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.ExchangeSeasonTokens;

    /// <summary>Network id of the nearby festival keeper.</summary>
    [SerializeOrder(0)]
    public ulong KeeperNetworkId { get; set; }

    /// <summary>Item id of the goods wanted, one of the running event's offers.</summary>
    [SerializeOrder(1)]
    public ushort ItemId { get; set; }

    /// <summary>How many to get, at least 1.</summary>
    [SerializeOrder(2)]
    public ushort Quantity { get; set; }
}
