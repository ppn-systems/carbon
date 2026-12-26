// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using System;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>The jump key, whose double press toggles flight in creative mode.</summary>
internal sealed class CreativeFlight(IWorldSession session, Action<string, NoticeTone> notify, HudUiState hudState, AutomationOptions options)
{
    private float _sinceLastPress = 999f;

    /// <summary>Returns whether the player jumps this frame.</summary>
    public bool Jump(in DesktopInputFrame input, float dt)
    {
        _sinceLastPress = MathF.Min(999f, _sinceLastPress + dt);
        bool canJumpInput = !hudState.IsCapturingText && !hudState.Windows.HasOpen;
        bool jump = (canJumpInput && input.JumpPressed) ||
            string.Equals(options.UiPreview, "jump", StringComparison.OrdinalIgnoreCase);
        if (canJumpInput && input.JumpPressed && session.IsLocalPlayerCreative)
        {
            if (_sinceLastPress <= 0.32f)
            {
                bool nextFlight = !session.IsLocalPlayerCreativeFlying;
                _ = session.TrySetCreativeFlight(nextFlight);
                notify(
                    GameText.Get(nextFlight ? "creative.flight_enabled" : "creative.flight_disabled"),
                    NoticeTone.Info);
                _sinceLastPress = 999f;
                jump = false;
            }
            else
            {
                _sinceLastPress = 0f;
            }
        }

        if (session.IsLocalPlayerCreativeFlying)
        {
            jump = false;
        }

        return jump;
    }
}
