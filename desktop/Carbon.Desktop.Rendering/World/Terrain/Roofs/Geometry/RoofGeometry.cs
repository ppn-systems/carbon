// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;

/// <summary>How a roof sits over its walls, in world pixels.</summary>
internal static class RoofGeometry
{
    /// <summary>UI: the roof floats this far above the wall tops (2.5D).</summary>
    internal const float Lift = 7f;

    /// <summary>UI: overhang past the walls.</summary>
    internal const float Eave = 3f;
}
