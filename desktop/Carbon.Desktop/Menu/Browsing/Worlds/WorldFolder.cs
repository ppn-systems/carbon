// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.IO;
using Carbon.Desktop.Abstractions.Singleplayer;

namespace Carbon.Desktop.Menu.Browsing.Worlds;

/// <summary>Opens the chosen local world's folder in the system's file browser.</summary>
internal sealed class WorldFolder
{
    private readonly Func<string, bool> _open;

    public WorldFolder(Func<string, bool>? open = null) =>
        _open = open ?? OpenInFileBrowser;

    /// <summary>Opens <paramref name="world"/>'s folder and returns what to say afterwards.</summary>
    public MenuStatus Open(LocalWorldEntry world)
    {
        ArgumentNullException.ThrowIfNull(world);
        try
        {
            if (!Directory.Exists(world.WorldDirectory))
            {
                return MenuStatus.Failed("singleplayer.status.folder_failed");
            }

            return _open(world.WorldDirectory)
                ? MenuStatus.None
                : MenuStatus.Failed("singleplayer.status.folder_failed");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return MenuStatus.Failed("singleplayer.status.folder_failed");
        }
    }

    private static bool OpenInFileBrowser(string path)
    {
        _ = Process.Start(new ProcessStartInfo
        {
            FileName = path,
            UseShellExecute = true,
        });
        return true;
    }
}
