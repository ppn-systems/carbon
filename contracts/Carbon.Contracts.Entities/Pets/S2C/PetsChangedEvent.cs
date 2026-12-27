// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Pets.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Serialization;

namespace Carbon.Contracts.Entities.Pets.S2C;

/// <summary>
/// The owner's stable, its pets and the chosen one (ADR-104 D7). Sent to the owner
/// only: at world entry, on every change and as the answer to a <see cref="PetCommand"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PetsChangedEvent : PacketBase<PetsChangedEvent>, IPacketStaticOpcode
{
    static PetsChangedEvent() => FormatterProvider.RegisterAllFormatters<PetWire>();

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

    /// <summary>The pets, by stable slot.</summary>
    [SerializeOrder(7)]
    public ReadOnlyMemory<PetWire> Pets { get; set; }
}
