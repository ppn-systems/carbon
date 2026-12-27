// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Entities.Pets;

/// <summary>One pet of the stable (ADR-104 D7).</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct PetWire
{
    /// <summary>Monster archetype.</summary>
    [SerializeOrder(0)]
    public ushort Species { get; set; }

    /// <summary>Its trait.</summary>
    [SerializeOrder(1)]
    public PetTrait Trait { get; set; }

    /// <summary>Level.</summary>
    [SerializeOrder(2)]
    public byte Level { get; set; }

    /// <summary>Experience toward the next level.</summary>
    [SerializeOrder(3)]
    public uint Experience { get; set; }

    /// <summary>Experience the next level needs; 0 at the top level.</summary>
    [SerializeOrder(4)]
    public uint ExperienceToNext { get; set; }

    /// <summary>0 to 100; a pet at 0 does not fight.</summary>
    [SerializeOrder(5)]
    public byte Fullness { get; set; }

    /// <summary>0 to 100.</summary>
    [SerializeOrder(6)]
    public byte Health { get; set; }

    /// <summary>Milliseconds until a knocked out pet returns; 0 when well.</summary>
    [SerializeOrder(7)]
    public uint KnockedOutMs { get; set; }
}
