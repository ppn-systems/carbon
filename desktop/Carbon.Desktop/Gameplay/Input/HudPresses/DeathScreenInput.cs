// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Death;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Composition;

namespace Carbon.Desktop.Gameplay.Input.HudPresses;

/// <summary>
/// Input while the death screen is open (ADR-031): Enter or a click on Respawn asks the server to respawn, and every other
/// gameplay input is swallowed. A click counts once the window shows, the confirm key once it stands (<see cref="Hud.Banners.DeathMotion"/>). <see cref="IDeathSession.TryRequestRespawn"/> sends at most one request until the server answers.
/// </summary>
internal static class DeathScreenInput
{
    /// <summary>Handles one frame of input; returns <see langword="true"/> while the player is dead (the scene skips the rest).</summary>
    public static bool Handle(
        IWorldCombatView combat, IWorldEconomyView economy, HudOverlayRenderer hud, bool confirmPressed, bool leftClickPressed, Vector2 mouseScreen,
        int viewportWidth, int viewportHeight, Action? leave = null)
    {
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(economy);
        ArgumentNullException.ThrowIfNull(hud);
        if (combat.Death.View is not DeathView death)
        {
            return false;
        }

        // The death screen is the only way back, so a HUD hidden with F1 comes back with it.
        hud.State.IsVisible = true;
        leftClickPressed &= hud.Elements.DeathScreen.TakesPointer;
        confirmPressed &= hud.Elements.DeathScreen.TakesConfirm;
        bool clickedRespawn = leftClickPressed && hud.Elements.DeathScreen.GetRespawnButtonRect(viewportWidth, viewportHeight).Contains(in mouseScreen);
        // Where the life ended the two buttons are: look on, and leave (ADR-202 D11).
        if (death.IsFinal)
        {
            if (leftClickPressed && hud.Elements.DeathScreen.GetReviveInPlaceButtonRect(viewportWidth, viewportHeight).Contains(in mouseScreen))
            {
                leave?.Invoke();
            }
            else if (confirmPressed || clickedRespawn)
            {
                _ = combat.Death.LookOn();
            }

            return true;
        }

        bool clickedReviveHere = leftClickPressed &&
            death.AffordsRevival(economy.LocalPlayerDiamonds) &&
            hud.Elements.DeathScreen.GetReviveInPlaceButtonRect(viewportWidth, viewportHeight).Contains(in mouseScreen);

        if (clickedReviveHere)
        {
            _ = combat.Death.TryRequestRespawn(RespawnMode.InPlaceWithDiamond);
        }
        else if (confirmPressed || clickedRespawn)
        {
            _ = combat.Death.TryRequestRespawn(RespawnMode.Sanctuary);
        }

        return true;
    }
}
