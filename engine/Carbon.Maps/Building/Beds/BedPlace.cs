// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;

namespace Carbon.Maps.Building.Beds;

/// <summary>One bed, both of its tiles: the anchor of the piece and the way it is turned.</summary>
/// <param name="AnchorX">World tile X of the top-left tile.</param>
/// <param name="AnchorY">World tile Y of the top-left tile.</param>
/// <param name="Rotation">The rotation the bed was placed with; it says at which end the pillow lies.</param>
public readonly record struct BedPlace(int AnchorX, int AnchorY, StructureRotation Rotation)
{
    /// <summary>Gets whether the bed lies east to west; otherwise north to south.</summary>
    public bool IsSideways => ((int)this.Rotation & 1) != 0;

    /// <summary>Gets the tiles from left to right.</summary>
    public int Width => this.IsSideways ? 2 : 1;

    /// <summary>Gets the tiles from top to bottom.</summary>
    public int Height => this.IsSideways ? 1 : 2;
}
