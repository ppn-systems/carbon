// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Maps.Roads;

/// <summary>A terrain-routed road or bridge segment between settlements, as a polyline in tile units.</summary>
/// <param name="Points">Polyline vertices (tile units).</param>
/// <param name="Level">Height level the road runs on.</param>
/// <param name="MinX">Bounding box left.</param>
/// <param name="MinY">Bounding box top.</param>
/// <param name="MaxX">Bounding box right.</param>
/// <param name="MaxY">Bounding box bottom.</param>
/// <param name="IsBridge">Whether this span crosses river/inland water as a wooden bridge.</param>
public sealed record RoadLink(
    float[] Points,
    byte Level,
    float MinX,
    float MinY,
    float MaxX,
    float MaxY,
    bool IsBridge = false);
