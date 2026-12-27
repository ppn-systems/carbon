// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Adventures.Codex;

/// <summary>One possible drop of a monster the character knows well enough (no drop weights exposed).</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct CodexDropWire
{
    /// <summary>Monster archetype.</summary>
    [SerializeOrder(0)]
    public ushort ArchetypeId { get; set; }

    /// <summary>Item it can drop.</summary>
    [SerializeOrder(1)]
    public ushort ItemId { get; set; }
}
