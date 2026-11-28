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
    /// Door is open, permitting unhindered movement through the threshold.
    /// </summary>
    Open = 1
}
