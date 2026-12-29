// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Serialization;

namespace Carbon.Contracts.Adventures.Fishing.S2C;

/// <summary>
/// Server push to the angler whose strike was in time (ADR-208 D4): the whole start of the contest. The client plays it at
/// once with the rule it shares with the server and sends its steps as <c>PlayFishFight</c>. It names no species, rarity or
/// seed. The moves do follow the fish's difficulty and temperament, so a changed client can guess at both and narrow down
/// the species (ADR-208 D4); the bite is spent by then, and letting go only loses that cast. Lengths are in track units and every rate is per step.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class FishFightStartedEvent : PacketBase<FishFightStartedEvent>, IPacketStaticOpcode
{
    static FishFightStartedEvent() => FormatterProvider.RegisterAllFormatters<FishMoveWire>();

    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.FishFightStartedEvent;

    /// <summary>Height of the zone.</summary>
    [SerializeOrder(0)]
    public ushort ZoneSize { get; set; }

    /// <summary>Where the mark starts.</summary>
    [SerializeOrder(1)]
    public ushort MarkStart { get; set; }

    /// <summary>What the gauge starts with.</summary>
    [SerializeOrder(2)]
    public ushort GaugeStart { get; set; }

    /// <summary>Gauge gained by a step that covers the mark.</summary>
    [SerializeOrder(3)]
    public ushort Fill { get; set; }

    /// <summary>Gauge lost by a step that does not.</summary>
    [SerializeOrder(4)]
    public ushort Drain { get; set; }

    /// <summary>First steps without drain.</summary>
    [SerializeOrder(5)]
    public ushort GraceSteps { get; set; }

    /// <summary>Steps after which the contest is lost.</summary>
    [SerializeOrder(6)]
    public ushort MaxSteps { get; set; }

    /// <summary>Speed a held step adds.</summary>
    [SerializeOrder(7)]
    public ushort Rise { get; set; }

    /// <summary>Speed a step let go takes.</summary>
    [SerializeOrder(8)]
    public ushort Fall { get; set; }

    /// <summary>Fastest the zone moves.</summary>
    [SerializeOrder(9)]
    public ushort TopSpeed { get; set; }

    /// <summary>Thousandths of its speed the zone keeps off the bottom.</summary>
    [SerializeOrder(10)]
    public ushort Bounce { get; set; }

    /// <summary>The mark's moves in order.</summary>
    [SerializeOrder(11)]
    public ReadOnlyMemory<FishMoveWire> Moves { get; set; }
}
