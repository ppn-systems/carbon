// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Networking.World.Chunks;

/// <summary>How a chunk delta request ended.</summary>
internal enum ChunkRequestOutcome
{
    /// <summary>The server sent the chunk's delta.</summary>
    Delta,

    /// <summary>The stream ended with no delta: an unmodified chunk, or a request the server refused.</summary>
    NoDelta,

    /// <summary>The request failed (timeout, disconnect).</summary>
    Failed,
}
