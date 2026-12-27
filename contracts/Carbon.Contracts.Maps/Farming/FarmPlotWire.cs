// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Maps.Farming;

/// <summary>The state of one farm plot (ADR-103 D8).</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct FarmPlotWire
{
    /// <summary>World tile X.</summary>
    [SerializeOrder(0)]
    public int TileX { get; set; }

    /// <summary>World tile Y.</summary>
    [SerializeOrder(1)]
    public int TileY { get; set; }

    /// <summary>What grows on it.</summary>
    [SerializeOrder(2)]
    public CropKind Crop { get; set; }

    /// <summary>Roofed, sprinkled or removed.</summary>
    [SerializeOrder(3)]
    public FarmPlotMarks Marks { get; set; }

    /// <summary>Seconds of growth the crop has had.</summary>
    [SerializeOrder(4)]
    public int GrownSeconds { get; set; }

    /// <summary>Seconds the plot stays watered.</summary>
    [SerializeOrder(5)]
    public int WateredSeconds { get; set; }
}
