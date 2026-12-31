// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;

/// <summary>
/// What the runs of one irregular roof add up to: where its ridge lies (along the long side of its bounds, at
/// <see cref="Mid"/> world pixels), the pixels it covers, and the tile row below its last one.
/// </summary>
internal readonly record struct IrregularRoof(int Start, int Count, bool RidgeX, float Mid, float Area, float Height, int BottomRow);
