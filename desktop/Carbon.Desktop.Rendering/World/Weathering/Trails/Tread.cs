// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Weathering.Trails;

/// <summary>What a walker presses the ground with.</summary>
internal enum Tread
{
    /// <summary>Nothing: they stand aside from the ground, swim, fly or lie.</summary>
    None = 0,

    /// <summary>Their own feet.</summary>
    Foot = 1,

    /// <summary>The hooves of what they ride.</summary>
    Hoof = 2,
}
