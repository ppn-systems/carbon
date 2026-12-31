// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;

/// <summary>Which edges a band shows on.</summary>
internal enum ShoreFacing
{
    /// <summary>Every edge.</summary>
    Any,

    /// <summary>Only where the water lies south of the land, so the bank is seen from the front.</summary>
    Front,

    /// <summary>Only where the edge looks towards the light of the upper left.</summary>
    Lit,

    /// <summary>Only where it looks away from it.</summary>
    Shaded,

    /// <summary>Only where the water lies north, west or east of the land, so no bank is seen.</summary>
    Back,
}
