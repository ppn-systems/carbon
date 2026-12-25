// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>The places a plate tries, the best first.</summary>
internal enum PlatePlace : byte
{
    /// <summary>No place: the plate is not drawn.</summary>
    None,

    /// <summary>Its own place over the head.</summary>
    Own,

    /// <summary>One row of its own height up.</summary>
    Up,

    /// <summary>Two rows up.</summary>
    UpTwice,

    /// <summary>Half its width to the left.</summary>
    Left,

    /// <summary>Half its width to the right.</summary>
    Right,

    /// <summary>Below the feet.</summary>
    Below,
}
