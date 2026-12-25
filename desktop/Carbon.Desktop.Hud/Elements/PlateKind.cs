// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Elements;

/// <summary>What a point is on, of the plates drawn over the world that take a press.</summary>
internal enum PlateKind : byte
{
    /// <summary>No plate.</summary>
    None,

    /// <summary>A plate that takes the press.</summary>
    Plate,

    /// <summary>A plate that takes the right button itself.</summary>
    Slots,

    /// <summary>The radar.</summary>
    Radar,
}
