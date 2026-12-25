// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>Who gets its place first when plates collide, in this order.</summary>
internal enum PlatePriority : byte
{
    /// <summary>The targeted, hovered or locked actor.</summary>
    Target,

    /// <summary>Players, the own character first.</summary>
    Player,

    /// <summary>Everyone else, nearest first.</summary>
    Other,

    /// <summary>A plate that is fading out: it never pushes a live one aside.</summary>
    Leaving,
}
