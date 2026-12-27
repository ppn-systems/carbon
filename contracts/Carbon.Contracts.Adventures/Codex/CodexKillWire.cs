// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Adventures.Codex;

/// <summary>The kills a character has recorded of one monster.</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct CodexKillWire
{
    /// <summary>Monster archetype.</summary>
    [SerializeOrder(0)]
    public ushort ArchetypeId { get; set; }

    /// <summary>Recorded kills, at least 1.</summary>
    [SerializeOrder(1)]
    public uint Kills { get; set; }
}
