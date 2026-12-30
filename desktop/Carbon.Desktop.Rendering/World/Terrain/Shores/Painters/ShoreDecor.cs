// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores.Painters;

/// <summary>What stands on a shore beyond its bands.</summary>
[Flags]
internal enum ShoreDecor
{
    None = 0,
    Turf = 1,
    Puddles = 2,
    Scum = 4,
    Reeds = 8,
    Ice = 16,
    Stones = 32,
    Basalt = 64,
}
