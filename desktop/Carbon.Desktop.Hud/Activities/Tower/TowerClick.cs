// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Activities.Tower;

/// <summary>What a press in the Tower window asks for.</summary>
internal enum TowerClick
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>Start a climb at a floor.</summary>
    Enter = 1,

    /// <summary>Claim a milestone's reward.</summary>
    Claim = 2,
}
