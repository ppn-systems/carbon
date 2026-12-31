// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Hud.Economy.Repair;

/// <summary>What a click in the repair window did.</summary>
public enum RepairTarget : byte
{
    /// <summary>The click missed the window's controls.</summary>
    None = 0,

    /// <summary>The close button was hit.</summary>
    Close = 1,

    /// <summary>An item row or a scroll arrow was hit and handled.</summary>
    Consumed = 2,

    /// <summary>The full-repair button was hit.</summary>
    RepairFull = 3,

    /// <summary>The partial-repair button was hit.</summary>
    RepairPartial = 4,
}
