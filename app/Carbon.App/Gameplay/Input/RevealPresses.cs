// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Hud.Composition;
using Carbon.App.Input;

namespace Carbon.App.Gameplay.Input;

/// <summary>
/// The mouse while the reveal is up (ADR-230 D6): a press is the reveal's alone, and stays its own until the button is let
/// go, so that the press that closes it does nothing in the world. The keys that move are left as they are.
/// </summary>
internal sealed class RevealPresses
{
    private bool _holds;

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
