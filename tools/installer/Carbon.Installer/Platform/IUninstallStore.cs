// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Installer.Platform;

/// <summary>Manages per-user (<c>HKCU</c>) Windows Installed Apps registration.</summary>
public interface IUninstallStore
{
    /// <summary>Registers or updates the Windows Installed Apps entry for Carbon.</summary>
    void Register(
        string slug,
        string displayName,
        string publisherName,
        string version,
        string installDir,
        string clientExePath,
        string uninstallExePath,
        string repositoryUrl,
        DateTimeOffset installedAtUtc);

    /// <summary>Removes the Windows Installed Apps entry for <paramref name="slug"/>.</summary>
    void Remove(string slug);

    /// <summary>Reads the currently registered installation directory, if present.</summary>
    string? FindInstallLocation(string slug);
}
