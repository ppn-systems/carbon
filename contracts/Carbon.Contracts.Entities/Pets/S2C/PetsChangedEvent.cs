// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Pets.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Pets.S2C;

/// <summary>
/// The owner's stable, as parallel arrays with one entry per pet, and the chosen pet (ADR-104 D7). Sent to the owner
/// only: at world entry, on every change and as the answer to a <see cref="PetCommand"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PetsChangedEvent : PacketBase<PetsChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.PetsChangedEvent;

    /// <summary>What just happened.</summary>
    [SerializeOrder(0)]
    public PetResult Result { get; set; }

    /// <summary>Where the chosen pet is.</summary>
    [SerializeOrder(1)]
    public PetPresence Presence { get; set; }

    /// <summary>Stable slot of the chosen pet, or 255 for none.</summary>
    [SerializeOrder(2)]
    public byte ActiveSlot { get; set; }

    /// <summary>Network id of the following pet, or 0.</summary>
    [SerializeOrder(3)]
    public ulong ActiveNetworkId { get; set; }

    /// <summary>Whether the chosen pet points at something (a monster or an ore).</summary>
    [SerializeOrder(4)]
    public bool HasHint { get; set; }

    /// <summary>World X of what the pet points at.</summary>
    [SerializeOrder(5)]
    public float HintX { get; set; }

    /// <summary>World Y of what the pet points at.</summary>
    [SerializeOrder(6)]
    public float HintY { get; set; }

    /// <summary>Monster archetype per pet.</summary>
    [SerializeOrder(7)]
    public ReadOnlyMemory<ushort> Species { get; set; }

    /// <summary><see cref="PetTrait"/> per pet.</summary>
    [SerializeOrder(8)]
    public ReadOnlyMemory<byte> Traits { get; set; }

    /// <summary>Level per pet.</summary>
    [SerializeOrder(9)]
    public ReadOnlyMemory<byte> Levels { get; set; }

    /// <summary>Experience toward the next level per pet.</summary>
    [SerializeOrder(10)]
    public ReadOnlyMemory<uint> Experience { get; set; }

    /// <summary>Experience the next level needs per pet; 0 at the top level.</summary>
    [SerializeOrder(11)]
    public ReadOnlyMemory<uint> ExperienceToNext { get; set; }

    /// <summary>Fullness per pet, 0 to 100; a pet at 0 does not fight.</summary>
    [SerializeOrder(12)]
    public ReadOnlyMemory<byte> Fullness { get; set; }

    /// <summary>Health per pet, 0 to 100.</summary>
    [SerializeOrder(13)]
    public ReadOnlyMemory<byte> Health { get; set; }

    /// <summary>Milliseconds until a knocked out pet returns, per pet; 0 when well.</summary>
    [SerializeOrder(14)]
    public ReadOnlyMemory<uint> KnockedOutMs { get; set; }
}
