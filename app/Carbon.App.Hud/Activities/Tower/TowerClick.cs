// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Hud.Activities.Tower;

/// <summary>What a press in the Tower window asks for.</summary>
internal enum TowerClick
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>Start a climb at the chosen floor.</summary>
    Enter = 1,

    /// <summary>Take what waits at the keeper.</summary>
    Claim = 2,

    /// <summary>Choose a floor of the drawn tower.</summary>
    Floor = 3,

    /// <summary>Choose the floor above.</summary>
    Up = 4,

    /// <summary>Choose the floor below.</summary>
    Down = 5,
}
