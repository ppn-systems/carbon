// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Elements;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>The jump key, whose double press toggles flight in creative mode.</summary>
internal sealed class CreativeFlight(IWorldCombatView view, IHeroRequests hero, Action<string, NoticeTone> notify, HudUiState hudState, AutomationOptions options)
{
    private float _sinceLastPress = 999f;

    /// <summary>Returns whether the player jumps this frame.</summary>
    public bool Jump(in DesktopInputFrame input, float dt)
    {
        _sinceLastPress = MathF.Min(999f, _sinceLastPress + dt);
        bool canJumpInput = !hudState.IsCapturingText && !hudState.Windows.HasOpen;
        bool jump = (canJumpInput && input.JumpPressed) ||
            string.Equals(options.UiPreview, "jump", StringComparison.OrdinalIgnoreCase);
        if (canJumpInput && input.JumpPressed && view.IsLocalPlayerCreative)
        {
            if (_sinceLastPress <= 0.32f)
            {
                bool nextFlight = !view.IsLocalPlayerFlying;
                _ = hero.TrySetCreativeFlight(nextFlight);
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

        if (view.IsLocalPlayerFlying)
        {
            jump = false;
        }

        return jump;
    }
}
