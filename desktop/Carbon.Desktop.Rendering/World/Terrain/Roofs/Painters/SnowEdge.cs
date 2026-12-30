// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;

/// <summary>The edges of a piece of roof that are its own rim, where the snow ends and the roof shows.</summary>
[Flags]
internal enum SnowEdge : byte
{
    None = 0,
    Top = 1,
    Bottom = 2,
    Left = 4,
    Right = 8,
    All = Top | Bottom | Left | Right,
}
