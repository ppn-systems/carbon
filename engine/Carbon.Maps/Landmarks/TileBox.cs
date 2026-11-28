// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Maps.Landmarks;

/// <summary>An axis-aligned collision box in world tile units.</summary>
/// <param name="MinX">Left edge.</param>
/// <param name="MinY">Top edge.</param>
/// <param name="MaxX">Right edge.</param>
/// <param name="MaxY">Bottom edge.</param>
public readonly record struct TileBox(float MinX, float MinY, float MaxX, float MaxY);
