// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Overlays.Plates;

/// <summary>Who gets a place first when plates collide, in this order; equals go by distance, nearest first.</summary>
internal enum PlatePriority : byte
{
    /// <summary>The locked actor, or the one under the pointer when none is locked.</summary>
    Target,

    /// <summary>Everyone else, the own character first.</summary>
    Near,

    /// <summary>The names of a heap of loot.</summary>
    Loot,

    /// <summary>A plate that is fading out: it never pushes a live one aside.</summary>
    Leaving,
}
