// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>Which of a chunk's eight neighbours are explored.</summary>
[Flags]
internal enum ExploredNeighbours : byte
{
    None = 0,
    NorthWest = 1,
    North = 2,
    NorthEast = 4,
    West = 8,
    East = 16,
    SouthWest = 32,
    South = 64,
    SouthEast = 128,
    All = NorthWest | North | NorthEast | West | East | SouthWest | South | SouthEast,
}
