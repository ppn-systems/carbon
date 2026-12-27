// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Environment.S2C;

/// <summary>
/// Lightning is about to strike a spot (ADR-091 D4). The server pushes it to the players who can see the spot,
/// <see cref="WarningSeconds"/> before the strike; nothing answers it. The strike itself sends no second packet: the
/// client plays it at <see cref="StrikeTick"/>, and damage arrives as ordinary combat hits.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class LightningWarningEvent : PacketBase<LightningWarningEvent>, IPacketStaticOpcode
{
    /// <summary>Radius of the strike and of its warning ring, in tiles.</summary>
    public const float RadiusTiles = 1.5f;

    /// <summary>Time between the warning and the strike, in seconds.</summary>
    public const float WarningSeconds = 1.5f;

    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.LightningWarningEvent;

    /// <summary>World X of the strike.</summary>
    [SerializeOrder(0)]
    public float X { get; set; }

    /// <summary>World Y of the strike.</summary>
    [SerializeOrder(1)]
    public float Y { get; set; }

    /// <summary>Server simulation tick of the strike.</summary>
    [SerializeOrder(2)]
    public ulong StrikeTick { get; set; }
}
