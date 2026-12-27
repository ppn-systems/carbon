// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Bounties.C2S;
using Carbon.Contracts.Common;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Bounties.S2C;

/// <summary>
/// Language-neutral daily bounty board state for one character (ADR-077).
/// Contract slots travel as parallel columns indexed by <see cref="SlotIndices"/>.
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

    /// <summary>Zero-based board slot index for each contract.</summary>
    [SerializeOrder(2)]
    public byte[] SlotIndices { get; set; } = [];

    /// <summary><see cref="BountyObjectiveKind"/> cast to <see cref="byte"/> per slot.</summary>
    [SerializeOrder(3)]
    public byte[] ObjectiveKinds { get; set; } = [];

    /// <summary><see cref="BountySlotState"/> cast to <see cref="byte"/> per slot.</summary>
    [SerializeOrder(4)]
    public byte[] SlotStates { get; set; } = [];

    /// <summary>Target monster archetype id per slot.</summary>
    [SerializeOrder(5)]
    public ushort[] TargetIds { get; set; } = [];

    /// <summary>Required kill count per slot.</summary>
    [SerializeOrder(6)]
    public ushort[] RequiredCounts { get; set; } = [];

    /// <summary>Kills counted so far per slot.</summary>
    [SerializeOrder(7)]
    public ushort[] CurrentCounts { get; set; } = [];

    /// <summary>Gold reward per slot.</summary>
    [SerializeOrder(8)]
    public int[] RewardGolds { get; set; } = [];

    /// <summary>Power and Potential reward per slot (ADR-080).</summary>
    [SerializeOrder(9)]
    public ulong[] RewardPotentials { get; set; } = [];

    /// <summary>Bonus reward item id per slot (0 if none).</summary>
    [SerializeOrder(10)]
    public ushort[] RewardItemIds { get; set; } = [];

    /// <summary>Bonus reward item stack count per slot.</summary>
    [SerializeOrder(11)]
    public ushort[] RewardItemCounts { get; set; } = [];

    /// <summary>Diamond reward per slot (ADR-080).</summary>
    [SerializeOrder(12)]
    public int[] RewardDiamonds { get; set; } = [];

    /// <summary>Number of daily bounty turns already consumed today.</summary>
    [SerializeOrder(13)]
    public byte DailyTurnsUsed { get; set; }

    /// <summary>Maximum number of daily bounty turns allowed per day.</summary>
    [SerializeOrder(14)]
    public byte MaxDailyTurns { get; set; }
}
