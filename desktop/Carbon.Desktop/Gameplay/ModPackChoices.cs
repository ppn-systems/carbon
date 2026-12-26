// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Configuration.Modding;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Menu;

namespace Carbon.Desktop.Gameplay;

/// <summary>Saves the pack choices of the pause menu's Mods page and reloads what they change.</summary>
internal sealed class ModPackChoices(IWorldSession session, HudOverlayRenderer hud, DesktopOptions options, MenuFlow flow)
{
    /// <summary>Saves once the menu no longer shows its mods page, whichever way it was left.</summary>
    public void SaveOnLeave(bool leavingWorld = false)
    {
        if (hud.SettingsWindow.Widget.Mods.State.IsDirty && (leavingWorld || !(hud.SettingsWindow.IsOpen && hud.SettingsWindow.Widget.CurrentPage == SettingsPage.Mods)))
        {
            this.Save();
        }
    }

    private void Save()
    {
        if (options.ResolveEffectiveModsDirectory() is { Length: > 0 } modsDir)
        {
            try
            {
                ModToggleStore.Save(modsDir, hud.SettingsWindow.Widget.Mods.State.BuildToggleDocument());
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"[Mods] Could not write the pack choices: {ex.Message}");
                hud.Toasts.Push(GameText.Get("settings.mods_save_failed"), NoticeTone.Warning);
                hud.SettingsWindow.Widget.Mods.State.Load(modsDir, session.ServerModAssets?.ServerMods ?? [], session.IsConnected);
                return;
            }
        }

        hud.SettingsWindow.Widget.Mods.State.MarkSaved();
        flow.Mods.ReloadLocalModAssets();
    }
}
