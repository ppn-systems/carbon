// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Baking;

/// <summary>The order chunks are baked in, the first first.</summary>
internal enum ChunkBakeUrgency
{
    /// <summary>Cannot wait: baked this frame, whatever the budget.</summary>
    Now,

    /// <summary>In view and out of date.</summary>
    SeenStale,

    /// <summary>Not yet seen, and a tile of its own changed.</summary>
    ChangedAhead,

    /// <summary>Not yet seen and without a mesh.</summary>
    Ahead,

    /// <summary>Not yet seen, and only a neighbour changed.</summary>
    StaleAhead,
}
