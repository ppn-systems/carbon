// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.Input;

namespace Carbon.App.Gameplay.Input;

/// <summary>
/// The mouse, Tab, Enter and the jump key while the reveal is up (ADR-230 D6): a press is the reveal's alone, and stays its own until the button is let
/// go, so that the press that closes it does nothing in the world. Tab and Enter are its buttons' before any window under
/// it. The keys that move are left as they are.
/// </summary>
internal sealed class RevealPresses
{
    private bool _holds;

    /// <summary>Gives Tab, Enter and the jump key to the reveal and returns what is left of the frame's input.</summary>
    public static DesktopInputFrame ApplyKeys(in DesktopInputFrame input, HudOverlay hud, HudState state)
    {
        if (!hud.Reveal.TakesPresses || state.IsCapturingText)
        {
            return input;
        }

        if (input.ChatTabPressed)
        {
            hud.Reveal.MoveFocus(input.ShiftHeld);
            return input with { ChatTabPressed = false, CycleTargetPressed = false };
        }

        // The jump key shows all while things are still coming; afterwards it is the game's again.
        if (input.JumpPressed && hud.Reveal.IsRolling)
        {
            hud.Reveal.Skip();
            return input with { JumpPressed = false };
        }

        if (input.ConfirmPressed)
        {
            hud.Reveal.Confirm();
            return input with { ConfirmPressed = false, ChatPressed = false };
        }

        return input;
    }

    /// <summary>Gives a press to the reveal and returns what is left of the frame's input.</summary>
    public DesktopInputFrame Apply(in DesktopInputFrame input, HudOverlay hud, int windowWidth, int windowHeight)
    {
        _holds &= input.LeftMouseDown || input.RightMouseDown;
        if (hud.Reveal.TakesPresses && (input.LeftClickPressed || input.RightClickPressed))
        {
            (Vector2 point, int width, int height) = hud.Surface.ToCanvas(input.MouseScreenPosition, windowWidth, windowHeight);
            if (width > 0 && height > 0)
            {
                hud.Reveal.Press(point, width, height);
                _holds = true;
            }
        }

        return _holds
            ? input with { LeftClickPressed = false, LeftMouseDown = false, RightClickPressed = false, RightMouseDown = false }
            : input;
    }
}
