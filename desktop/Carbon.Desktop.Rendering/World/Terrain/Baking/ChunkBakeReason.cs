// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Baking;

/// <summary>Why a chunk is baked.</summary>
internal enum ChunkBakeReason
{
    /// <summary>In view without any mesh: it was not baked ahead.</summary>
    Missing,

    /// <summary>Baked before it is seen.</summary>
    Ahead,

    /// <summary>Its mesh shows a world that has changed.</summary>
    Stale,
}
