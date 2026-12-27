// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Defence.S2C;

/// <summary>
/// Server push about a base defence battle (ADR-096 D8): sent every second to the entitled players near it, once when it
/// ends, and to the blower when the war horn is refused. Nothing answers it.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class DefenceChangedEvent : PacketBase<DefenceChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.DefenceChangedEvent;

    /// <summary>State of the battle, or the refusal.</summary>
    [SerializeOrder(0)]
    public DefencePhase Phase { get; set; }

    /// <summary>Guard post tile X.</summary>
    [SerializeOrder(1)]
    public int PostTileX { get; set; }

    /// <summary>Guard post tile Y.</summary>
    [SerializeOrder(2)]
    public int PostTileY { get; set; }

    /// <summary>Running wave, from 1.</summary>
    [SerializeOrder(3)]
    public byte Wave { get; set; }

    /// <summary>Waves of a battle.</summary>
    [SerializeOrder(4)]
    public byte WaveCount { get; set; }

    /// <summary>Battle monsters alive.</summary>
    [SerializeOrder(5)]
    public ushort MonstersLeft { get; set; }

    /// <summary>Durability of the guard post as a share of its maximum.</summary>
    [SerializeOrder(6)]
    public float PostDurability { get; set; }

    /// <summary>Seconds until the next wave; for <see cref="DefencePhase.Cooldown"/>, until the plot may fight again.</summary>
    [SerializeOrder(7)]
    public ushort Seconds { get; set; }
}
