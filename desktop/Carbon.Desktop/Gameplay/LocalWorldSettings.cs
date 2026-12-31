// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Menu;

namespace Carbon.Desktop.Gameplay;

/// <summary>The settings of a local world changed from inside it: its game mode and whether cheats are allowed.</summary>
internal sealed class LocalWorldSettings(IWorldCombatView combat, HudOverlayRenderer hud, LocalWorlds worlds, PlayTarget target)
{
    public void ToggleGameMode()
    {
        if (!target.IsOwnWorld || !hud.State.LocalCheatsEnabled)
        {
            return;
        }

        bool creative = hud.State.AskedGameMode is { } asked ? asked == GameMode.Creative : combat.IsLocalPlayerCreative;
        GameMode next = creative ? GameMode.Survival : GameMode.Creative;
        if (this.TrySetGameMode(next))
        {
            hud.Toasts.Push(
                GameText.Get(next == GameMode.Creative ? "settings.gamemode_switched_creative" : "settings.gamemode_switched_survival"),
                NoticeTone.Info);
        }
    }

    // A paused world answers only when it goes on, so the menu shows what was asked until then (ADR-199 D6).
    private bool TrySetGameMode(GameMode mode)
    {
        bool sent = worlds.Host.TrySetGameMode(mode);
        if (sent && hud.State.IsWorldHeld)
        {
            hud.State.AskedGameMode = mode;
        }

        return sent;
    }

    public void ToggleCheats()
    {
        if (!target.IsOwnWorld || target.ActiveLocalWorld is not { } world)
        {
            return;
        }

        HudUiState state = hud.State;
        bool allowed = !state.LocalCheatsEnabled;
        if (!worlds.Host.TrySetCheatsEnabled(allowed))
        {
            return;
        }

        if (!allowed && world.DefaultGameMode == GameMode.Survival)
        {
            _ = this.TrySetGameMode(GameMode.Survival);
        }

        try
        {
            LocalWorldEntry updated = worlds.Store.Update(world.Id, world.Name, allowed);
            target.PlayLocally(updated);
            state.LocalCheatsEnabled = updated.AllowCheats;
            state.LocalCheatsUsed = updated.CheatsUsed;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The running world has the change already; only the file is behind.
            Console.Error.WriteLine($"[Worlds] Could not write the world: {ex.Message}");
            hud.Toasts.Push(GameText.Get("singleplayer.status.save_failed"), NoticeTone.Warning);
            state.LocalCheatsEnabled = allowed;
            state.LocalCheatsUsed |= allowed;
        }

        hud.Toasts.Push(GameText.Get(allowed ? "settings.local_cheats_enabled" : "settings.local_cheats_disabled"), NoticeTone.Info);
    }
}
