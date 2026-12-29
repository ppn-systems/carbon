// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace Carbon.Installer.Platform;

/// <summary>Clones and relaunches interactive <c>Uninstall.exe</c> from <c>%TEMP%</c> so the install folder can be deleted synchronously.</summary>
public static class TempUninstallRelauncher
{
    /// <summary>Returns <see langword="true"/> when an interactive uninstall process running inside the install or data directory should relaunch from <c>%TEMP%</c>.</summary>
    public static bool ShouldRelaunchFromTemp(
        CommandArguments arguments,
        string? currentProcessPath,
        string? playerDataDir = null,
        string? tempRoot = null)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        if (arguments.Mode != CommandMode.Uninstall
            || arguments.FromTemp
            || arguments.Silent
            || string.IsNullOrWhiteSpace(currentProcessPath))
        {
            return false;
        }

        string effectiveTempRoot = string.IsNullOrWhiteSpace(tempRoot) ? Path.GetTempPath() : tempRoot;
        if (InstallPaths.IsPathInsideDirectory(currentProcessPath, effectiveTempRoot))
        {
            return false;
        }

        string effectivePlayerDataDir = string.IsNullOrWhiteSpace(playerDataDir)
            ? InstallPaths.PlayerDataDirectory()
            : playerDataDir;

        return InstallPaths.IsPathInsideDirectory(currentProcessPath, arguments.InstallDir)
            || InstallPaths.IsPathInsideDirectory(currentProcessPath, effectivePlayerDataDir);
    }

    /// <summary>Copies <paramref name="sourceExecutablePath"/> to a unique executable path in <paramref name="tempRoot"/>.</summary>
    public static string StageCloneBinary(string sourceExecutablePath, string? tempRoot = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceExecutablePath);

        string clonePath = InstallPaths.TempUninstallerPath(tempRoot);
        string? cloneParent = Path.GetDirectoryName(clonePath);
        if (!string.IsNullOrEmpty(cloneParent))
        {
            _ = Directory.CreateDirectory(cloneParent);
        }

        File.Copy(sourceExecutablePath, clonePath, overwrite: true);
        return clonePath;
    }

    /// <summary>Attempts to clone the running uninstaller into <c>%TEMP%</c> and start it with <c>--from-temp</c>.</summary>
    public static bool TryRelaunch(CommandArguments arguments, string currentProcessPath, int currentProcessId)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentException.ThrowIfNullOrWhiteSpace(currentProcessPath);

        string fullInstallDir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(arguments.InstallDir));
        string? clonePath = null;
        try
        {
            clonePath = StageCloneBinary(currentProcessPath);
            ProcessStartInfo startInfo = new()
            {
                FileName = clonePath,
                WorkingDirectory = Path.GetTempPath(),
                UseShellExecute = false,
            };

            foreach (string arg in arguments.ToTempRelaunchArguments(currentProcessId, fullInstallDir))
            {
                startInfo.ArgumentList.Add(arg);
            }

            using Process? child = Process.Start(startInfo);
            if (child is not null)
            {
                return true;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception)
        {
        }

        if (!string.IsNullOrEmpty(clonePath))
        {
            try
            {
                if (File.Exists(clonePath))
                {
                    File.Delete(clonePath);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }

        return false;
    }
}
