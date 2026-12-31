// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.VectorArt.Compiled;

/// <summary>What the front wall of a house is made of.</summary>
[Flags]
public enum HouseWalls
{
    /// <summary>No wall.</summary>
    None = 0,

    /// <summary>Plaster between timber.</summary>
    Plaster = 1,

    /// <summary>Laid stone.</summary>
    Stone = 2,

    /// <summary>Clay.</summary>
    Clay = 4,
}
