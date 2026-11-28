// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Construction;

/// <summary>
/// Geometry mode used by drag-to-build placement (RimWorld DrawStyle concept, ADR-046).
/// </summary>
public enum BuildDrawMode : byte
{
    /// <summary>Places one footprint at the aimed tile.</summary>
    SingleTile = 0,

    /// <summary>Places footprints along an orthogonal or Bresenham line between drag start and cursor.</summary>
    Line = 1,

    /// <summary>Places footprints along the 1-tile perimeter of the dragged rectangle (walls).</summary>
    EmptyRectangle = 2,

    /// <summary>Fills the entire dragged rectangle with footprints (floors / roofs / bridges).</summary>
    FilledRectangle = 3,
}
