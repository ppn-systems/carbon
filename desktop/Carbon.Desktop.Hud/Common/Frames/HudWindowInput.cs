// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Social.Parties;

namespace Carbon.Desktop.Hud.Common.Frames;

/// <summary>
/// One frame's input for the open window: where the pointer is, the canvas it is on, what its buttons do and the keys a
/// window reads.
/// </summary>
internal readonly record struct HudWindowInput(
    Vector2 Mouse,
    int ViewportWidth,
    int ViewportHeight,
    bool LeftPressed = false,
    bool LeftHeld = false,
    bool RightPressed = false,
    bool Shift = false,
    int Wheel = 0,
    bool Confirm = false,
    bool Tab = false,
    bool PingPressed = false,
    PartyPingKind PingKind = default,
    bool Ctrl = false,
    bool Alt = false,
    bool Drop = false,
    float Dt = 0f)
{
    /// <summary>Gets which button the click being handled came from.</summary>
    public HudMouseButton Button { get; init; } = HudMouseButton.Left;
}
