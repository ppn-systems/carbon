// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Entities.Vitals;

/// <summary>A skill still cooling down.</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct SkillCooldownWire
{
    /// <summary>The skill.</summary>
    [SerializeOrder(0)]
    public ushort SkillId { get; set; }

    /// <summary>Seconds left.</summary>
    [SerializeOrder(1)]
    public float RemainingSeconds { get; set; }
}
