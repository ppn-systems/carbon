// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Compiled;

namespace Carbon.Desktop.Rendering.World.Terrain.Marks;

/// <summary>A thing against a front: which, the left edge of its box in world pixels and the row of the wall.</summary>
internal readonly record struct WallThing(CompiledHouseArt Art, float X, int Row);
