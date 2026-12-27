// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Bounties.C2S;
using Carbon.Contracts.Common;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Bounties.S2C;

/// <summary>
/// Language-neutral daily bounty board state for one character (ADR-077).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class BountyBoardReply : PacketBase<BountyBoardReply>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.BountyBoardReply;

    /// <summary><see cref="OpStatus.Ok"/>, or why the preceding <see cref="BountyBoardAction"/> was refused.</summary>
    [SerializeOrder(0)]
    public OpStatus Status { get; set; }

    /// <summary>Current world day number that the daily contracts belong to.</summary>
    [SerializeOrder(1)]
    public int DayNumber { get; set; }

    /// <summary>The contract slots, in board order.</summary>
    [SerializeOrder(2)]
    public BountyContractWire[] Contracts { get; set; } = [];

    /// <summary>Number of daily bounty turns already consumed today.</summary>
    [SerializeOrder(3)]
    public byte DailyTurnsUsed { get; set; }

    /// <summary>Maximum number of daily bounty turns allowed per day.</summary>
    [SerializeOrder(4)]
    public byte MaxDailyTurns { get; set; }
}
