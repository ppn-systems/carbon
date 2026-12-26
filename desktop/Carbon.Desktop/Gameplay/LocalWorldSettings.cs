// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Menu;

namespace Carbon.Desktop.Gameplay;

/// <summary>The settings of a local world changed from inside it: its game mode and whether cheats are allowed.</summary>
internal sealed class LocalWorldSettings(IWorldSession session, HudOverlayRenderer hud, MenuFlow flow)
{
    public void ToggleGameMode()
    {
        if (!flow.Target.IsSingleplayer || !hud.State.LocalCheatsEnabled)
        {
            return;
        }

        GameMode next = session.IsLocalPlayerCreative ? GameMode.Survival : GameMode.Creative;
        if (flow.LocalWorld.TrySetGameMode(next))
        {
            hud.PushNotification(
                GameText.Get(next == GameMode.Creative ? "settings.gamemode_switched_creative" : "settings.gamemode_switched_survival"),
                NoticeTone.Info);
        }
    }

    public void ToggleCheats()
    {
        if (!flow.Target.IsSingleplayer || flow.Target.ActiveLocalWorld is not { } world)
        {
            return;
        }

        HudUiState state = hud.State;
        bool allowed = !state.LocalCheatsEnabled;
        if (!flow.LocalWorld.TrySetCheatsEnabled(allowed))
        {
            return;
        }

        if (!allowed && world.DefaultGameMode == GameMode.Survival)
        {
            _ = flow.LocalWorld.TrySetGameMode(GameMode.Survival);
        }

        try
        {
            LocalWorldEntry updated = flow.Worlds.Update(world.Id, world.Name, allowed);
            flow.Target.PlayLocally(updated);
            state.LocalCheatsEnabled = updated.AllowCheats;
            state.LocalCheatsUsed = updated.CheatsUsed;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The running world has the change already; only the file is behind.
            Console.Error.WriteLine($"[Worlds] Could not write the world: {ex.Message}");
            hud.PushNotification(GameText.Get("singleplayer.status.save_failed"), NoticeTone.Warning);
            state.LocalCheatsEnabled = allowed;
            state.LocalCheatsUsed |= allowed;
        }

        hud.PushNotification(GameText.Get(allowed ? "settings.local_cheats_enabled" : "settings.local_cheats_disabled"), NoticeTone.Info);
    }
}
