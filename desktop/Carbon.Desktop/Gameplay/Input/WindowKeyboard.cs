// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>
/// The Tab and Enter half of the window keyboard contract (<c>docs/art/hud-ui.md</c>, "Keyboard"): Tab walks the top
/// window's controls, and Enter on a focused one becomes a click on it, so every window answers through its own click
/// handler. Runs once per frame, before anything else reads the input.
/// </summary>
internal static class WindowKeyboard
{
    /// <summary>Returns <paramref name="input"/> with the keys the focus used turned into what they do.</summary>
    public static DesktopInputFrame Apply(in DesktopInputFrame input, IWorldSession session, HudOverlayRenderer hud, HudUiState state, int windowWidth, int windowHeight)
    {
        bool windowOpen = state.HasActiveModal || session.LocalDeath is not null;
        if (!windowOpen || input.LeftClickPressed || input.RightClickPressed || input.ScrollSlotDelta != 0)
        {
            hud.Input.ClearFocus();
        }

        // Keys typed into a text field belong to the field.
        if (!windowOpen || state.IsCapturingText)
        {
            return input;
        }

        if (input.ChatTabPressed)
        {
            hud.Input.MoveFocus(session, input.ShiftHeld, windowWidth, windowHeight);
            return input with { ChatTabPressed = false, CycleTargetPressed = false };
        }

        if (input.ConfirmPressed &&
            (hud.Input.TryGetFocusPoint(session, windowWidth, windowHeight, out Vector2 point) ||
             hud.Input.TryGetDefaultConfirmPoint(windowWidth, windowHeight, out point)))
        {
            return input with { ConfirmPressed = false, LeftClickPressed = true, MouseScreenPosition = point };
        }

        return input;
    }
}
