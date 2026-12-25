// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>The sides of a plot on which another plot lies.</summary>
[Flags]
internal enum PlotSides
{
    None = 0,
    North = 1,
    East = 2,
    South = 4,
    West = 8,
}
