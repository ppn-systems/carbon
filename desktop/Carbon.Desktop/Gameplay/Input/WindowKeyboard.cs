// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>
/// The Tab and Enter half of the window keyboard contract (<c>docs/art/hud-ui.md</c>, "Keyboard"): Tab walks the top
/// window's controls, and Enter on a focused one becomes one whole click on it, so every window answers through its own
/// click handler. Runs once per frame, before anything else reads the input.
/// </summary>
internal sealed class WindowKeyboard
{
    // Where the click Enter started is released on the next frame.
    private Vector2? _release;

    /// <summary>Returns <paramref name="input"/> with the keys the focus used turned into what they do.</summary>
    public DesktopInputFrame Apply(in DesktopInputFrame input, IWorldSession session, HudOverlayRenderer hud, HudUiState state, int windowWidth, int windowHeight)
    {
        if (_release is Vector2 release)
        {
            // The press and the release are both at the focused point; the real pointer takes no part in the click.
            _release = null;
            return input with
            {
                ConfirmPressed = false,
                LeftClickPressed = false,
                LeftMouseDown = false,
                RightClickPressed = false,
                RightMouseDown = false,
                MouseScreenPosition = release,
            };
        }

        bool windowOpen = state.Windows.HasOpen || session.Death.View is not null;
        if (!windowOpen || input.LeftClickPressed || input.RightClickPressed || input.ScrollSlotDelta != 0)
        {
            hud.Input.ClearFocus();
        }

        // Keys typed into a text field belong to the field.
        if (!windowOpen || state.IsCapturingText)
        {
            return input;
        }

        hud.Input.ValidateFocus(session, windowWidth, windowHeight);
        if (input.ChatTabPressed)
        {
            hud.Input.MoveFocus(session, input.ShiftHeld, windowWidth, windowHeight);
            return input with { ChatTabPressed = false, CycleTargetPressed = false };
        }

        // A slider takes its value from the pointer or from Left and Right; Enter has none to give it.
        if (input.ConfirmPressed && hud.Input.IsFocusOnSlider)
        {
            return input with { ConfirmPressed = false };
        }

        if (input.ConfirmPressed &&
            (hud.Input.TryGetFocusPoint(session, windowWidth, windowHeight, out Vector2 point) ||
             hud.Input.TryGetDefaultConfirmPoint(windowWidth, windowHeight, out point)))
        {
            // While the pointer holds a button its own click or drag is running, so Enter waits.
            if (input.LeftMouseDown)
            {
                return input with { ConfirmPressed = false };
            }

            _release = point;
            return input with { ConfirmPressed = false, LeftClickPressed = true, LeftMouseDown = true, MouseScreenPosition = point };
        }

        return input;
    }
}
