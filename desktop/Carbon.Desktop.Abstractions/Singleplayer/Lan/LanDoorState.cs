// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Singleplayer.Lan;

/// <summary>Whether others on the same network may join the local world (ADR-203 D1).</summary>
public enum LanDoorState : byte
{
    /// <summary>Only the owner can be in the world.</summary>
    Closed = 0,

    /// <summary>The world was asked to open and has not answered.</summary>
    Opening = 1,

    /// <summary>Others may join.</summary>
    Open = 2,

    /// <summary>The world was asked to close and has not answered.</summary>
    Closing = 3,
}
