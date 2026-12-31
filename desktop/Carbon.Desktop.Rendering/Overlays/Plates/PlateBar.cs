// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Overlays.Plates;

/// <summary>The sizes of a health bar over an actor.</summary>
internal enum PlateBar : byte
{
    /// <summary>No bar.</summary>
    None,

    /// <summary>A short bar alone.</summary>
    Small,

    /// <summary>A bar under a name.</summary>
    Named,

    /// <summary>The target's: taller, with quarter marks.</summary>
    Target,
}
