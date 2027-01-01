// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Abstractions.World.Snapshots.Environment;

/// <summary>A construction site or a deconstruction, as <c>MapConstructionChangedEvent</c> tells it.</summary>
/// <param name="TileX">Anchor tile.</param>
/// <param name="TileY">Anchor tile.</param>
/// <param name="StructureType">The structure's type.</param>
/// <param name="Rotation">Its rotation.</param>
/// <param name="Stage">The construction stage.</param>
/// <param name="Size">Footprint, width in the low four bits and height in the high four.</param>
/// <param name="Progress">Progress from 0 to 1.</param>
/// <param name="IsDeconstruction">Whether the progress is of taking it down.</param>
public readonly record struct ConstructionSnapshot(
    int TileX,
    int TileY,
    byte StructureType,
    byte Rotation,
    byte Stage,
    byte Size,
    float Progress,
    bool IsDeconstruction);
