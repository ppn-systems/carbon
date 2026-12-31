// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Overlays.Plates;

/// <summary>The places a plate tries, the best first; the two sides of its row are equals.</summary>
internal enum PlatePlace : byte
{
    /// <summary>No place: the plate is not drawn.</summary>
    None,

    /// <summary>Its own place over the head.</summary>
    Own,

    /// <summary>Aside in its row, to the left, by as much as it must.</summary>
    Left,

    /// <summary>Aside in its row, to the right, by as much as it must.</summary>
    Right,

    /// <summary>One row of its own height up.</summary>
    Up,

    /// <summary>Two rows up.</summary>
    UpTwice,

    /// <summary>Below the feet.</summary>
    Below,
}
