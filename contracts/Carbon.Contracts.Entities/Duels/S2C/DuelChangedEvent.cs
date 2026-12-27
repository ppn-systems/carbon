// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Duels.S2C;

/// <summary>
/// Server tells one player where their duel stands (ADR-084): on every change, and once a second while it runs. The
/// receiver shows it; the times are the server's.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class DuelChangedEvent : PacketBase<DuelChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.DuelChangedEvent;

    /// <summary>Where the duel stands.</summary>
    [SerializeOrder(0)]
    public DuelPhase Phase { get; set; }

    /// <summary>The result or refusal, when <see cref="Phase"/> is <see cref="DuelPhase.Ended"/>.</summary>
    [SerializeOrder(1)]
    public DuelResult Result { get; set; }

    /// <summary>Whether the receiver is the invited player.</summary>
    [SerializeOrder(2)]
    public bool Incoming { get; set; }

    /// <summary>Network id of the other player.</summary>
    [SerializeOrder(3)]
    public ulong OpponentNetworkId { get; set; }

    /// <summary>Centre of the ring, world X.</summary>
    [SerializeOrder(4)]
    public float CenterX { get; set; }

    /// <summary>Centre of the ring, world Y.</summary>
    [SerializeOrder(5)]
    public float CenterY { get; set; }

    /// <summary>Radius of the ring in world units.</summary>
    [SerializeOrder(6)]
    public float Radius { get; set; }

    /// <summary>Milliseconds left of the invitation, the countdown or the fight.</summary>
    [SerializeOrder(7)]
    public uint TimeLeftMs { get; set; }

    /// <summary>Milliseconds left to return to the ring; 0 while inside.</summary>
    [SerializeOrder(8)]
    public uint ReturnMs { get; set; }
}
