// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;

namespace Carbon.Desktop.Networking.Singleplayer;

/// <summary>
/// Locates the integrated <c>Carbon.Host</c> sidecar executable and its runtime working directory (ADR-064).
/// </summary>
internal static class LocalHostLocator
{
    internal static string? ResolveHostBinary(string? configuredPath, string baseDirectory)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            string expanded = Path.GetFullPath(configuredPath.Trim());
            return File.Exists(expanded) ? expanded : null;
        }

        if (string.IsNullOrWhiteSpace(baseDirectory))
        {
            return null;
        }

        string exeName = OperatingSystem.IsWindows() ? "Carbon.Host.exe" : "Carbon.Host";
        string besideExe = Path.Combine(baseDirectory, exeName);
        if (File.Exists(besideExe))
        {
            return besideExe;
        }

        string nestedHost = Path.Combine(baseDirectory, "host", exeName);
        return File.Exists(nestedHost) ? nestedHost : null;
    }

    internal static string ResolveWorkingDirectory(string baseDirectory, string hostBinary)
    {
        string? hostDir = Path.GetDirectoryName(hostBinary);
        if (!string.IsNullOrEmpty(hostDir) && Directory.Exists(Path.Combine(hostDir, "config")))
        {
            return hostDir;
        }

        string? found = FindResourcesRoot(baseDirectory) ?? FindResourcesRoot(hostDir);
        return found ?? hostDir ?? baseDirectory;
    }

    private static string? FindResourcesRoot(string? startDirectory)
    {
        if (string.IsNullOrWhiteSpace(startDirectory))
        {
            return null;
        }

        DirectoryInfo? dir = new(startDirectory);
        for (int i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "resources", "config")))
            {
                return dir.FullName;
            }
        }

        return null;
    }
}
