// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;

/// <summary>What foam, if any, breaks on a shore.</summary>
internal enum ShoreFoam
{
    /// <summary>Still water.</summary>
    None,

    /// <summary>Surf on sand, leaving the wet band darker behind it.</summary>
    Surf,

    /// <summary>A thin line at half the strength.</summary>
    Thin,

    /// <summary>Sparse grey foam on basalt.</summary>
    Grey,

    /// <summary>Foam at the stones only.</summary>
    Stones,
}
