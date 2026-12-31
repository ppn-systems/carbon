// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Marks;

/// <summary>The mark of a tile: which drawing of the land, whether mirrored, and where in the tile it lies (0..1 on each axis).</summary>
internal readonly record struct GroundMark(int Variant, bool Mirrored, float AlongX, float AlongY);
