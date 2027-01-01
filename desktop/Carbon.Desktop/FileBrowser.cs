// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics;

namespace Carbon.Desktop;

/// <summary>The system's file browser.</summary>
internal static class FileBrowser
{
    /// <summary>Opens <paramref name="folder"/>; a system that cannot throws.</summary>
    /// <returns><see langword="true"/>: the system took it.</returns>
    public static bool Show(string folder)
    {
        using Process? browser = Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true });
        return true;
    }
}
