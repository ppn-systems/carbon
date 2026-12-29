// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Adventures.Codex;

/// <summary>The heaviest a character has landed of one fish (ADR-209).</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct CodexFishWire
{
    /// <summary>The fish's item id.</summary>
    [SerializeOrder(0)]
    public ushort ItemId { get; set; }

    /// <summary>Its weight in grams.</summary>
    [SerializeOrder(1)]
    public uint Grams { get; set; }
}
