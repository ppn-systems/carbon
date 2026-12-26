// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Configuration.Modding;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Menu.Browsing;

namespace Carbon.Desktop.Menu.ModPacks;

/// <summary>
/// The packs the player is choosing on the Mods screen (ADR-071): reading them from the folder and the server, saving
/// the choice and saying which packs were left out.
/// </summary>
internal sealed class ModPackChoice(DesktopOptions options, IWorldSession session, EffectiveModAssets assets, Action<MenuStatus> status)
{
    /// <summary>Gets the packs and which of them are chosen.</summary>
    public SettingsModState State { get; } = new();

    /// <summary>Reads the packs with the choice saved.</summary>
    public void Load() => this.State.Load(
        options.ResolveEffectiveModsDirectory(), session.ServerModAssets?.ServerMods ?? [], session.IsConnected);

    /// <summary>Reads the packs again, keeping the choice made here.</summary>
    public void Refresh() => this.State.Refresh(
        options.ResolveEffectiveModsDirectory(), session.ServerModAssets?.ServerMods ?? [], session.IsConnected);

    /// <summary>Says which packs were left out, or clears the status when none were.</summary>
    public void SayLeftOut()
    {
        IReadOnlyList<ModLeftOut> leftOut = this.State.LeftOut;
        status(leftOut.Count == 0 ? MenuStatus.None : new MenuStatus(LeftOutWording.Describe(leftOut), IsError: true));
    }

    /// <summary>
    /// Saves a changed choice and reloads what it dresses. A choice that cannot be written is said so, the packs are
    /// read again as really saved, and the result is <see langword="false"/>.
    /// </summary>
    public bool TrySave()
    {
        if (!this.State.IsDirty)
        {
            return true;
        }

        if (options.ResolveEffectiveModsDirectory() is { Length: > 0 } modsDir)
        {
            try
            {
                ModToggleStore.Save(modsDir, this.State.BuildToggleDocument());
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"[Mods] Could not write the pack choices: {ex.Message}");
                this.Load();
                status(MenuStatus.Failed("settings.mods_save_failed"));
                return false;
            }
        }

        this.State.MarkSaved();
        assets.ReloadLocalModAssets();
        return true;
    }
}
