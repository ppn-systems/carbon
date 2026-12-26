// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>One frame's pointer for the open window: where it is, the canvas it is on and what its buttons do.</summary>
internal readonly record struct HudWindowInput(
    Vector2 Mouse,
    int ViewportWidth,
    int ViewportHeight,
    bool LeftPressed,
    bool LeftHeld,
    bool RightPressed = false,
    bool Shift = false,
    int Wheel = 0);
