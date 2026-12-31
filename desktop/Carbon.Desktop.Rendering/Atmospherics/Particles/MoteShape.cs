// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Atmospherics.Particles;

/// <summary>The cells of art a mote covers: never more than three.</summary>
internal enum MoteShape : byte
{
    /// <summary>One art pixel.</summary>
    Dot,

    /// <summary>Two art pixels side by side.</summary>
    Wide,

    /// <summary>Two art pixels, one over the other.</summary>
    Tall,

    /// <summary>A cluster of three.</summary>
    Cluster,
}

