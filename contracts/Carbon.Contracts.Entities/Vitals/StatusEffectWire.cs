// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Entities.Vitals;

/// <summary>One active status effect (ADR-029 D9).</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct StatusEffectWire
{
    /// <summary>Effect id (<c>status_effects.json</c> <c>id</c>).</summary>
    [SerializeOrder(0)]
    public ushort EffectId { get; set; }

    /// <summary>Stacks (severity for derived effects).</summary>
    [SerializeOrder(1)]
    public byte Stacks { get; set; }

    /// <summary>Remaining milliseconds; 0 while a derived condition holds.</summary>
    [SerializeOrder(2)]
    public uint RemainingMs { get; set; }

    /// <summary>Full duration of the latest application in milliseconds; 0 for derived effects.</summary>
    [SerializeOrder(3)]
    public uint DurationMs { get; set; }

    /// <summary>Damage per pulse (all stacks) for damage effects, otherwise the effect's multiplier.</summary>
    [SerializeOrder(4)]
    public float Magnitude { get; set; }

    /// <summary>Source kind (none, monster, food, needs, heavy hit, sleep).</summary>
    [SerializeOrder(5)]
    public byte SourceKind { get; set; }

    /// <summary>Source detail: the monster archetype id, or 0.</summary>
    [SerializeOrder(6)]
    public ushort SourceId { get; set; }

    /// <summary>Level (amplifier), 1 = I (ADR-036); derived effects are level 1.</summary>
    [SerializeOrder(7)]
    public byte Level { get; set; }
}
