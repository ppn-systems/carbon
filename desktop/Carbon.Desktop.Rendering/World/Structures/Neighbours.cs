// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>The sides of a tile on which what stands there goes on into the neighbour.</summary>
[Flags]
internal enum Neighbours : byte
{
    None = 0,
    North = 1,
    East = 2,
    South = 4,
    West = 8,
}
