// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Attacks.S2C;

/// <summary>
/// A charge was lit (ADR-228 D10): the server sends it once to those who see where it lands; it is answered by nothing.
/// The broken rock and the hits of the blast arrive as their own packets.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ChargeLitEvent : PacketBase<ChargeLitEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.ChargeLitEvent;

    /// <summary>Where it was thrown from, world X.</summary>
    [SerializeOrder(0)]
    public float FromX { get; set; }

    /// <summary>Where it was thrown from, world Y.</summary>
    [SerializeOrder(1)]
    public float FromY { get; set; }

    /// <summary>Where it lies, world X.</summary>
    [SerializeOrder(2)]
    public float X { get; set; }

    /// <summary>Where it lies, world Y.</summary>
    [SerializeOrder(3)]
    public float Y { get; set; }

    /// <summary>The radius of the blast in tiles.</summary>
    [SerializeOrder(4)]
    public float ReachTiles { get; set; }

    /// <summary>The world tick it goes off.</summary>
    [SerializeOrder(5)]
    public ulong BlastTick { get; set; }
}
