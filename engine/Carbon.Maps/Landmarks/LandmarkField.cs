// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Maps.Landmarks;

/// <summary>A fenced crop field (walkable, flat) in world tile units.</summary>
/// <param name="MinX">Left edge.</param>
/// <param name="MinY">Top edge.</param>
/// <param name="MaxX">Right edge.</param>
/// <param name="MaxY">Bottom edge.</param>
/// <param name="Crop">Crop variant.</param>
public readonly record struct LandmarkField(float MinX, float MinY, float MaxX, float MaxY, byte Crop);
