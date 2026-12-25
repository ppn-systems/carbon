// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>Who gets a place first when plates collide, in this order; equals go by distance, nearest first.</summary>
internal enum PlatePriority : byte
{
    /// <summary>The targeted, hovered or locked actor.</summary>
    Target,

    /// <summary>Everyone else, the own character first.</summary>
    Near,

    /// <summary>A plate that is fading out: it never pushes a live one aside.</summary>
    Leaving,
}
