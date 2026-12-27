// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Parties.S2C;

/// <summary>
/// One member's condition (ADR-101 D7), sent to the members of the party at most twice a second and only when it changed.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PartyVitalsChangedEvent : PacketBase<PartyVitalsChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.PartyVitalsChangedEvent;

    /// <summary>The member's index in the last <see cref="PartyChangedEvent"/>.</summary>
    [SerializeOrder(0)]
    public byte Slot { get; set; }

    /// <summary>Current health.</summary>
    [SerializeOrder(1)]
    public int Health { get; set; }

    /// <summary>Maximum health.</summary>
    [SerializeOrder(2)]
    public int MaxHealth { get; set; }

    /// <summary>Current mana.</summary>
    [SerializeOrder(3)]
    public int Mana { get; set; }

    /// <summary>Maximum mana.</summary>
    [SerializeOrder(4)]
    public int MaxMana { get; set; }

    /// <summary>Power (SM); the client names the realm from it.</summary>
    [SerializeOrder(5)]
    public ulong Power { get; set; }

    /// <summary>World position X, in pixels.</summary>
    [SerializeOrder(6)]
    public int X { get; set; }

    /// <summary>World position Y, in pixels.</summary>
    [SerializeOrder(7)]
    public int Y { get; set; }

    /// <summary>World id the member is in.</summary>
    [SerializeOrder(8)]
    public string WorldId { get; set; } = string.Empty;

    /// <summary>Whether the member is dead.</summary>
    [SerializeOrder(9)]
    public bool IsDead { get; set; }
}
