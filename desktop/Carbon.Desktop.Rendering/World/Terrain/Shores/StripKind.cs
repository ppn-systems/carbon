// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>What a strip beside an edge covers, in art pixels from the line unless said otherwise.</summary>
internal enum StripKind
{
    /// <summary>From the line into the land, or into the water when negative, as far as the reach.</summary>
    Band,

    /// <summary>From the tile edge to a line that lies in the land: water over land.</summary>
    Flood,

    /// <summary>From a line that lies in the water to the tile edge: land over water.</summary>
    Spit,
}
