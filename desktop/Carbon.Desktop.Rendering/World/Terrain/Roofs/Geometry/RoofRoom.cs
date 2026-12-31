// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Compiled;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;

/// <summary>
/// An enclosed room: its bounds with the walls around it, its floor tiles in <see cref="HousesInView"/>, and what its
/// roof and front need to know. <see cref="int.MinValue"/> stands for no stove or no door.
/// </summary>
internal readonly record struct RoofRoom(
    int MinX,
    int MinY,
    int MaxX,
    int MaxY,
    int TileStart,
    int TileCount,
    RoofStyle Style,
    RoofEmblem Emblem,
    bool IsRectangular,
    int StoveX,
    int StoveY,
    int DoorX,
    int DoorY,
    HouseUses Use = HouseUses.None);
