// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using System;
using System.Diagnostics;
using System.IO;
using Carbon.Configuration.Modding;
using Carbon.Desktop.Menu.Browsing;

namespace Carbon.Desktop.Menu.ModPacks;

/// <summary>The folder the player's packs are kept in, opened in the system's file browser.</summary>
internal sealed class PackFolder(PathOptions options)
{
    /// <summary>Makes the folder if it is missing and opens it; returns what to say afterwards.</summary>
    public MenuStatus Open()
    {
        try
        {
            string? modsDir = options.ResolveEffectiveModsDirectory();
            if (string.IsNullOrWhiteSpace(modsDir))
            {
                modsDir = Path.Combine(AppContext.BaseDirectory, ModDirectoryLocator.DefaultFolderName);
            }

            _ = Directory.CreateDirectory(modsDir);
            _ = Process.Start(new ProcessStartInfo
            {
                FileName = modsDir,
                UseShellExecute = true,
            });
            return MenuStatus.None;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return MenuStatus.Failed("settings.mods_folder_error");
        }
    }
}
