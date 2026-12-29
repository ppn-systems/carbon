// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;

namespace Carbon.Installer;

/// <summary>Canonical installation paths, staging directories, and Windows registration keys for Carbon.</summary>
public static class InstallPaths
{
    /// <summary>Single canonical installation root under <c>%LocalAppData%\Programs\Carbon</c>.</summary>
    public static string InstallDirectory(string productName = ProductIdentity.DisplayName)
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "Programs", productName);
    }

    /// <summary>Player save, world, screenshot, and config directory (<c>%LocalAppData%\Carbon</c>).</summary>
    public static string PlayerDataDirectory()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, ProductIdentity.DisplayName);
    }

    /// <summary>Local community mod packs directory inside <paramref name="installDir"/>.</summary>
    public static string ModsDirectory(string installDir) => Path.Combine(installDir, "mods");

    /// <summary>Staging directory for downloaded update archives.</summary>
    public static string StagingDirectory(string installDir) => Path.Combine(installDir, ".staging");

    /// <summary>Temporary extraction directory used before atomic swap.</summary>
    public static string ExtractDirectory(string installDir) => Path.Combine(installDir, ".extract");

    /// <summary>Temporary rollback backup directory used during atomic update swaps.</summary>
    public static string BackupDirectory(string installDir) => Path.Combine(installDir, ".backup");

    /// <summary>Single-instance named mutex for the installer.</summary>
    public static string MutexName(string slug = ProductIdentity.Slug) => $@"Local\PPNSystems.Installer.{slug}";

    /// <summary>Uninstall registry subkey path under <c>HKCU</c> for Windows Installed Apps.</summary>
    public static string UninstallRegistryKeyPath(string slug = ProductIdentity.Slug) =>
        $@"Software\Microsoft\Windows\CurrentVersion\Uninstall\PPNSystems.{slug}";

    /// <summary>Per-user Start Menu shortcut path for launching Carbon.</summary>
    public static string StartMenuShortcutPath(string displayName = ProductIdentity.DisplayName)
    {
        string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        return Path.Combine(programs, displayName, $"{displayName}.lnk");
    }

    /// <summary>Per-user Start Menu shortcut path for launching the Carbon uninstaller.</summary>
    public static string StartMenuUninstallShortcutPath(string displayName = ProductIdentity.DisplayName)
    {
        string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        return Path.Combine(programs, displayName, $"Uninstall {displayName}.lnk");
    }

    /// <summary>Per-user Desktop shortcut path for launching Carbon.</summary>
    public static string DesktopShortcutPath(string displayName = ProductIdentity.DisplayName)
    {
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        return Path.Combine(desktop, $"{displayName}.lnk");
    }

    /// <summary>Returns <see langword="true"/> when <paramref name="candidatePath"/> is equal to or inside <paramref name="directoryPath"/>.</summary>
    public static bool IsPathInsideDirectory(string? candidatePath, string? directoryPath)
    {
        if (string.IsNullOrWhiteSpace(candidatePath) || string.IsNullOrWhiteSpace(directoryPath))
        {
            return false;
        }

        string fullCandidate = Path.TrimEndingDirectorySeparator(Path.GetFullPath(candidatePath.Trim()));
        string fullDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directoryPath.Trim()));
        return string.Equals(fullCandidate, fullDirectory, StringComparison.OrdinalIgnoreCase)
            || fullCandidate.StartsWith(fullDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Returns a unique temporary path for cloning or relocating the uninstaller binary.</summary>
    public static string TempUninstallerPath(string? tempRoot = null)
    {
        string root = string.IsNullOrWhiteSpace(tempRoot) ? Path.GetTempPath() : tempRoot;
        return Path.Combine(root, $"Carbon-Uninstall-{Guid.NewGuid():N}.exe");
    }

    /// <summary>Returns <see langword="true"/> when <paramref name="directoryPath"/> exists and contains at least one entry.</summary>
    public static bool HasEntries(string directoryPath)
    {
        if (string.IsNullOrWhiteSpace(directoryPath) || !Directory.Exists(directoryPath))
        {
            return false;
        }

        using IEnumerator<string> enumerator = Directory.EnumerateFileSystemEntries(directoryPath).GetEnumerator();
        return enumerator.MoveNext();
    }

    /// <summary>Validates that <paramref name="rawInstallDir"/> does not target a drive root, Windows directory, or player data directory.</summary>
    public static string ValidateTargetDirectory(string? rawInstallDir, string playerDataDir)
    {
        if (string.IsNullOrWhiteSpace(rawInstallDir))
        {
            throw new InvalidOperationException("Target installation directory cannot be empty.");
        }

        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rawInstallDir.Trim()));
        string? root = Path.GetPathRoot(full);
        if (!string.IsNullOrEmpty(root)
            && string.Equals(full, Path.TrimEndingDirectorySeparator(root), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Refusing to target a drive root directory.");
        }

        if (OperatingSystem.IsWindows())
        {
            string windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (!string.IsNullOrWhiteSpace(windowsDir))
            {
                string trimmedWin = Path.TrimEndingDirectorySeparator(Path.GetFullPath(windowsDir));
                if (string.Equals(full, trimmedWin, StringComparison.OrdinalIgnoreCase)
                    || full.StartsWith(trimmedWin + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("Refusing to target the Windows system directory.");
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(playerDataDir))
        {
            string fullPlayerData = Path.TrimEndingDirectorySeparator(Path.GetFullPath(playerDataDir));
            if (string.Equals(full, fullPlayerData, StringComparison.OrdinalIgnoreCase)
                || full.StartsWith(fullPlayerData + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Refusing to target the player data directory.");
            }
        }

        return full;
    }
}
