// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Adventures.Fishing;

/// <summary>One move of the fish mark in a contest: it eases to a place over some steps.</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct FishMoveWire
{
    /// <summary>Where on the track it ends, from the bottom.</summary>
    [SerializeOrder(0)]
    public ushort Target { get; set; }

    /// <summary>Steps the move takes.</summary>
    [SerializeOrder(1)]
    public ushort Steps { get; set; }
}
