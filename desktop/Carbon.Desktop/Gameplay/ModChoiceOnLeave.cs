// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Hud.Settings.Mods;
using Carbon.Desktop.Menu.ModPacks;

namespace Carbon.Desktop.Gameplay;

/// <summary>The pack choice of the pause menu's Mods page: read as the window opens, saved as the page is left.</summary>
internal sealed class ModChoiceOnLeave(HudOverlayRenderer hud, ModChoiceStore store)
{
    private ModChoice Choice => hud.SettingsWindow.Widget.Mods.Choice;

    /// <summary>Reads the packs with the choice saved.</summary>
    public void Load() => store.Load(this.Choice);

    /// <summary>Saves once the menu no longer shows its mods page, whichever way it was left.</summary>
    public void SaveOnLeave(bool leavingWorld = false)
    {
        bool showsMods = hud.SettingsWindow.IsOpen && hud.SettingsWindow.Widget.CurrentPage == SettingsPage.Mods;
        if (this.Choice.IsDirty && (leavingWorld || !showsMods) && !store.TrySave(this.Choice))
        {
            hud.Toasts.Push(GameText.Get("settings.mods_save_failed"), NoticeTone.Warning);
        }
    }
}
