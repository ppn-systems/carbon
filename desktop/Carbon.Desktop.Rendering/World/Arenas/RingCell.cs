// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Arenas;

/// <summary>What a run of a ground ring's cells is made of.</summary>
internal enum RingCell : byte
{
    /// <summary>The trodden earth between two chalk strokes.</summary>
    Soil,

    /// <summary>A chalk stroke, on the side toward the light.</summary>
    Chalk,

    /// <summary>The shade a chalk stroke throws down and to the right.</summary>
    Shade,
}
