// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Installer.Platform;

/// <summary>Creates and removes per-user Windows Start Menu and Desktop shortcuts.</summary>
public interface IShortcutStore
{
    /// <summary>Creates Start Menu and/or Desktop shortcuts for Carbon and its uninstaller.</summary>
    void CreateShortcuts(
        string displayName,
        string clientExePath,
        string uninstallExePath,
        string installDir,
        string? appUserModelId,
        bool createStartMenu,
        bool createDesktop);

    /// <summary>Removes Carbon Start Menu and Desktop shortcuts.</summary>
    void RemoveShortcuts(string displayName);
}
