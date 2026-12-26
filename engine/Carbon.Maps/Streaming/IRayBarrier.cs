// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Streaming;

/// <summary>Which tiles end a ray. A value type each, so the walk calls it without a virtual call.</summary>
internal interface IRayBarrier
{
    /// <summary>
    /// Gets whether the ray ends in tile (<paramref name="x"/>, <paramref name="y"/>), entered from the tile next to it.
    /// The tile the ray starts in is asked with itself as the one before.
    /// </summary>
    bool Closes(int fromX, int fromY, int x, int y);
}
