// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Towers.C2S;
using Carbon.Contracts.Common;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Towers.S2C;

/// <summary>
/// Tower progress and run state (ADR-095 D7). The reply to <see cref="TowerCommand"/>, and pushed to a climber when the
/// run changes and once a second. It never carries the content of a wave that has not spawned.
/// Reward columns are filled only in replies; a push leaves them empty.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class TowerChangedEvent : PacketBase<TowerChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.TowerChangedEvent;

    /// <summary><see cref="OpStatus.Ok"/>, or the refusal status.</summary>
    [SerializeOrder(0)]
    public OpStatus Status { get; set; }

    /// <summary>Refusal detail.</summary>
    [SerializeOrder(1)]
    public TowerError Error { get; set; }

    /// <summary>Whether this is the reply to a command (and carries progress and rewards).</summary>
    [SerializeOrder(2)]
    public bool IsReply { get; set; }

    /// <summary>State of the own run.</summary>
    [SerializeOrder(3)]
    public TowerPhase Phase { get; set; }

    /// <summary>Why the run ended, with <see cref="TowerPhase.Ended"/>.</summary>
    [SerializeOrder(4)]
    public TowerEndReason EndReason { get; set; }

    /// <summary>Current floor, or 0 without a run.</summary>
    [SerializeOrder(5)]
    public byte Floor { get; set; }

    /// <summary>Monsters still alive on the floor.</summary>
    [SerializeOrder(6)]
    public byte MonstersLeft { get; set; }

    /// <summary>Seconds left on the floor timer or on the rest.</summary>
    [SerializeOrder(7)]
    public ushort SecondsLeft { get; set; }

    /// <summary>Highest floor ever cleared (replies only).</summary>
    [SerializeOrder(8)]
    public byte HighestFloor { get; set; }

    /// <summary>Bit <c>n</c> set when milestone <c>n</c> (floor <c>5 (n + 1)</c>) was paid this week (replies only).</summary>
    [SerializeOrder(9)]
    public byte ClaimedMask { get; set; }

    /// <summary>Gold of each milestone, lowest first.</summary>
    [SerializeOrder(10)]
    public int[] RewardGolds { get; set; } = [];

    /// <summary>Item ids of the milestones, two per milestone; 0 for none.</summary>
    [SerializeOrder(11)]
    public ushort[] RewardItemIds { get; set; } = [];

    /// <summary>Stack sizes matching <see cref="RewardItemIds"/>.</summary>
    [SerializeOrder(12)]
    public ushort[] RewardItemCounts { get; set; } = [];
}
