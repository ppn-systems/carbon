// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>A rectangle of tiles, both edges inclusive.</summary>
internal readonly record struct TileBounds(int MinX, int MinY, int MaxX, int MaxY);
