// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Contracts.Maps.Farming;

/// <summary>What is true of a farm plot besides its crop.</summary>
[Flags]
public enum FarmPlotMarks : byte
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>The plot is under a roof, so rain does not water it.</summary>
    Roofed = 1,

    /// <summary>The plot is gone.</summary>
    Removed = 2,

    /// <summary>A sprinkler waters the plot, so it stays wet (ADR-125).</summary>
    Sprinkled = 4,
}
