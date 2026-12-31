// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;

/// <summary>Tile columns of a run that share the edges the roof shows past: <paramref name="From"/> to before <paramref name="To"/>.</summary>
internal readonly record struct RoofSpan(int From, int To, SnowEdge Open);
