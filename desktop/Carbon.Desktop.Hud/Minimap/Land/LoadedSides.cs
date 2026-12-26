// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>Which of a chunk's four neighbours are loaded, whose edge tiles a bake reads for shores and ledges.</summary>
[Flags]
internal enum LoadedSides : byte
{
    None = 0,
    North = 1,
    South = 2,
    West = 4,
    East = 8,
    All = North | South | West | East,
}
