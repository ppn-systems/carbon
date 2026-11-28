// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Maps.Building.Structures;

/// <summary>
/// Operational state of a constructed door passage.
/// </summary>
public enum DoorState : byte
{
    /// <summary>
    /// Door is closed, blocking entity movement and physical passage.
    /// </summary>
    Closed = 0,

    /// <summary>
    /// Door is open temporarily and auto-closes once empty.
    /// </summary>
    Open = 1,

    /// <summary>
    /// Door is pinned open by the player and will not auto-close.
    /// </summary>
    HoldOpen = 2
}
