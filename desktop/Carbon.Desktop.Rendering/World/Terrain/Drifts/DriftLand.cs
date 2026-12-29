// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Drifts;

/// <summary>What of a land drifts over the edge of its paving.</summary>
internal enum DriftLand
{
    /// <summary>Nothing drifts; grass leans over the curb on its own.</summary>
    None = 0,

    /// <summary>Tongues of sand in the land's own tones.</summary>
    Sand = 1,

    /// <summary>Drifts of snow.</summary>
    Snow = 2,
}
