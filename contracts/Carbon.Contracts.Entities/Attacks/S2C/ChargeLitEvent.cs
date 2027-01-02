// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Attacks.S2C;

/// <summary>
/// A charge was lit (ADR-228 D10, ADR-229 D4): the server sends it once to those who see its tile; it is answered by nothing.
/// The broken rock and the hits of the blast arrive as their own packets.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ChargeLitEvent : PacketBase<ChargeLitEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.ChargeLitEvent;

    /// <summary>Where it lies, world X.</summary>
    [SerializeOrder(0)]
    public float X { get; set; }

    /// <summary>Where it lies, world Y.</summary>
    [SerializeOrder(1)]
    public float Y { get; set; }

    /// <summary>The radius of the blast in tiles.</summary>
    [SerializeOrder(2)]
    public float ReachTiles { get; set; }

    /// <summary>The world tick it goes off.</summary>
    [SerializeOrder(3)]
    public ulong BlastTick { get; set; }
}
