// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Towers.S2C;

/// <summary>
/// Tower progress and run state (ADR-225). The reply to the tower requests, and pushed to a climber when the run changes,
/// once a second, and when a floor has paid. It never carries the content of a wave that has not spawned, nor a chance.
/// A push that names <see cref="PaidFloor"/> tells the pay and nothing of the run.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class TowerChangedEvent : PacketBase<TowerChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.TowerChangedEvent;

    /// <summary>Refusal detail.</summary>
    [SerializeOrder(0)]
    public TowerError Error { get; set; }

    /// <summary>Whether this is the reply to a command.</summary>
    [SerializeOrder(1)]
    public bool IsReply { get; set; }

    /// <summary>State of the own run.</summary>
    [SerializeOrder(2)]
    public TowerPhase Phase { get; set; }

    /// <summary>Why the run ended, with <see cref="TowerPhase.Ended"/>.</summary>
    [SerializeOrder(3)]
    public TowerEndReason EndReason { get; set; }

    /// <summary>Current floor, or 0 without a run.</summary>
    [SerializeOrder(4)]
    public ushort Floor { get; set; }

    /// <summary>Monsters still alive on the floor.</summary>
    [SerializeOrder(5)]
    public byte MonstersLeft { get; set; }

    /// <summary>Seconds left on the floor timer or on the rest.</summary>
    [SerializeOrder(6)]
    public ushort SecondsLeft { get; set; }

    /// <summary>Time limit of the floor or of the rest that is counting down, or of a floor in a progress reply.</summary>
    [SerializeOrder(7)]
    public ushort LimitSeconds { get; set; }

    /// <summary>Highest floor ever passed (progress replies only).</summary>
    [SerializeOrder(8)]
    public ushort HighestFloor { get; set; }

    /// <summary>The floor this push tells the first pay of, or 0.</summary>
    [SerializeOrder(9)]
    public ushort PaidFloor { get; set; }

    /// <summary>With <see cref="PaidFloor"/> the gold that floor paid; in a progress reply the gold that waits.</summary>
    [SerializeOrder(10)]
    public int Gold { get; set; }

    /// <summary>With <see cref="PaidFloor"/> whether some of it waits at the keeper.</summary>
    [SerializeOrder(11)]
    public bool IsHeld { get; set; }

    /// <summary>With <see cref="PaidFloor"/> the items that floor paid; in a progress reply the items that wait.</summary>
    [SerializeOrder(12)]
    public TowerItemWire[] Items { get; set; } = [];

    /// <summary>What the heights pay, lowest first (progress replies only).</summary>
    [SerializeOrder(13)]
    public TowerHeightWire[] Heights { get; set; } = [];

    /// <summary>The things the chests can hold, height after height (progress replies only).</summary>
    [SerializeOrder(14)]
    public TowerItemWire[] ChestItems { get; set; } = [];
}
