// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.WorldBosses.S2C;

/// <summary>
/// The scheduled world boss as one player sees it (ADR-102 D9). The server pushes it once a second to every player of the
/// Overworld while a turn is announced, running or just over; nothing answers it. It carries no place before the
/// announcement.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class WorldBossChangedEvent : PacketBase<WorldBossChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.WorldBossChangedEvent;

    /// <summary>Where the turn stands.</summary>
    [SerializeOrder(0)]
    public WorldBossPhase Phase { get; set; }

    /// <summary>Monster archetype of the boss.</summary>
    [SerializeOrder(1)]
    public ushort Species { get; set; }

    /// <summary>World X of the appearance.</summary>
    [SerializeOrder(2)]
    public float X { get; set; }

    /// <summary>World Y of the appearance.</summary>
    [SerializeOrder(3)]
    public float Y { get; set; }

    /// <summary>Milliseconds until the appearance while announced, until it leaves while active.</summary>
    [SerializeOrder(4)]
    public uint TimeLeftMs { get; set; }

    /// <summary>Boss health left, in thousandths.</summary>
    [SerializeOrder(5)]
    public ushort HealthPermille { get; set; }

    /// <summary>The receiver's damage, in thousandths of the boss's maximum health.</summary>
    [SerializeOrder(6)]
    public ushort DamagePermille { get; set; }

    /// <summary>Blows the receiver landed.</summary>
    [SerializeOrder(7)]
    public ushort Hits { get; set; }

    /// <summary>Seconds the receiver spent near the boss.</summary>
    [SerializeOrder(8)]
    public ushort NearSeconds { get; set; }

    /// <summary>Whether the receiver has earned a reward.</summary>
    [SerializeOrder(9)]
    public bool Qualified { get; set; }

    /// <summary>Gold paid to the receiver.</summary>
    [SerializeOrder(10)]
    public long Gold { get; set; }

    /// <summary>Units of material paid to the receiver.</summary>
    [SerializeOrder(11)]
    public ushort Items { get; set; }

    /// <summary>Tiles around the appearance where nothing can be built while the turn is announced or running.</summary>
    [SerializeOrder(12)]
    public ushort NoBuildTiles { get; set; }
}
