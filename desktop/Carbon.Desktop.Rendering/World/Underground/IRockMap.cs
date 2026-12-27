// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Underground;

/// <summary>Which tiles are rock. Implemented by a struct over the world and by the drawn maps of the tests.</summary>
internal interface IRockMap
{
    /// <summary>Gets whether a tile is solid rock.</summary>
    bool IsRock(int tileX, int tileY);
}
