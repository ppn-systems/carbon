// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Input.HudPresses;

/// <summary>
/// What is left of a frame's input while the player only looks on (ADR-202): moving about, the map, the zoom, the menu and
/// the keys that act on the picture. The pointer presses nothing until a window or the menu is open.
/// </summary>
internal static class LookingOnInput
{
    public static DesktopInputFrame Of(in DesktopInputFrame input, bool windowOpen)
    {
        DesktopInputFrame kept = CoveredInput.Of(in input) with
        {
            MoveDirection = input.MoveDirection,
            Sprint = input.Sprint,
            ShiftHeld = input.ShiftHeld,
            ZoomMultiplier = input.ZoomMultiplier,
            ToggleMinimapPressed = input.ToggleMinimapPressed,
            EscapePressed = input.EscapePressed,
            FullscreenPressed = input.FullscreenPressed,
        };

        return !windowOpen
            ? kept
            : kept with
            {
                LeftClickPressed = input.LeftClickPressed,
                LeftMouseDown = input.LeftMouseDown,
                ScrollSlotDelta = input.ScrollSlotDelta,
                ConfirmPressed = input.ConfirmPressed,
                ChatTabPressed = input.ChatTabPressed,
                ChatUpPressed = input.ChatUpPressed,
                ChatDownPressed = input.ChatDownPressed,
            };
    }
}
