// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>
/// Gives a frame's input to the open window.
/// The order is the scene's input priority.
/// </summary>
internal sealed class OpenWindowInput(
    IWorldSession session,
    HudInput hudInput,
    HudUiState hudState)
{
    /// <summary>Returns <see langword="false"/> when no window is open, so the input is the world's.</summary>
    public bool Handle(in DesktopInputFrame input, int windowWidth, int windowHeight, float dt)
    {
        // A hidden HUD draws no window: the input is the world's.
        if (!hudState.IsVisible)
        {
            return false;
        }

        switch (hudState.Windows.Current)
        {
            case null:
                return false;
            // A window that only a server fills has no input of its own in a solo world.
            case PlayerTradeWindow or SocialWindow when hudState.IsSingleplayer:
                return false;
            default:
                HudWindowInput frame = WindowFrames.Of(in input, windowWidth, windowHeight, dt, hudState.IsCapturingText);
                hudInput.DeliverInput(session, in frame);
                return true;
        }
    }
}
