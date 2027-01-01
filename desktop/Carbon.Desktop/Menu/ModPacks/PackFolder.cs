// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.Desktop.Menu.Browsing;

namespace Carbon.Desktop.Menu.ModPacks;

/// <summary>The folder the player's packs are kept in, shown in the system's file browser.</summary>
/// <param name="options">Where the packs are set to be.</param>
/// <param name="defaultFolder">Where they are kept when no folder of them is set or found.</param>
/// <param name="show">How the machine shows a folder.</param>
internal sealed class PackFolder(PathOptions options, string defaultFolder, Func<string, bool> show)
{
    /// <summary>Makes the folder if it is missing and opens it; returns what to say afterwards.</summary>
    public MenuStatus Open()
    {
        try
        {
            string? modsDir = options.ResolveEffectiveModsDirectory();
            if (string.IsNullOrWhiteSpace(modsDir))
            {
                modsDir = defaultFolder;
            }

            _ = Directory.CreateDirectory(modsDir);
            return show(modsDir) ? MenuStatus.None : MenuStatus.Failed("settings.mods_folder_error");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return MenuStatus.Failed("settings.mods_folder_error");
        }
    }
}
