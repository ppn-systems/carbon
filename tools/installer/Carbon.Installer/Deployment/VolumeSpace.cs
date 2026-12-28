// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;

namespace Carbon.Installer.Deployment;

/// <summary>Queries available free disk space on the target installation volume.</summary>
internal static class VolumeSpace
{
    internal static bool TryGetFreeBytes(string path, out ulong freeBytes)
    {
        freeBytes = 0;
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            string? root = Path.GetPathRoot(Path.GetFullPath(path));
            if (string.IsNullOrEmpty(root))
            {
                return false;
            }

            DriveInfo drive = new(root);
            if (!drive.IsReady)
            {
                return false;
            }

            freeBytes = (ulong)Math.Max(0L, drive.AvailableFreeSpace);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
