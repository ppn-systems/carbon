// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;

/// <summary>One column of the snow on a roof: from <paramref name="From"/> down to <paramref name="To"/>.</summary>
internal readonly record struct SnowColumn(float X, float Width, float From, float To);
