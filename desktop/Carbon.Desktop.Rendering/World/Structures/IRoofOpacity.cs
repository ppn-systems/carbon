// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>How far the roofs over the ground are closed.</summary>
internal interface IRoofOpacity
{
    /// <summary>Gets the opacity of the roof over a tile; 0 for a tile under no roof.</summary>
    float OfTile(int tileX, int tileY);
}
