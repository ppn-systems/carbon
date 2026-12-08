// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>Terrain elevation used to route rivers; must be deterministic.</summary>
public interface IRoutingTerrain
{
    /// <summary>Samples the routing elevation (0..1) at a world tile.</summary>
    /// <param name="worldX">World tile X.</param>
    /// <param name="worldY">World tile Y.</param>
    /// <returns>Elevation before river valleys are carved.</returns>
    float SampleRoutingElevation(int worldX, int worldY);
}
