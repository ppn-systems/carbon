// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Installer.Platform;

namespace Carbon.Installer.Deployment;

/// <summary>Atomically swaps extracted binaries into the canonical Carbon install directory while preserving <c>mods\</c>.</summary>
public static class DirectoryTransaction
{
    /// <summary>Moves existing binaries to <paramref name="backupDir"/>, preserving <c>mods\</c> and staging folders.</summary>
    public static void BackupExisting(string installDir, string backupDir)
    {
        IoRetry.Run(() =>
        {
            string stagingDir = Path.GetFullPath(InstallPaths.StagingDirectory(installDir));
            string extractDir = Path.GetFullPath(InstallPaths.ExtractDirectory(installDir));
            string fullBackupDir = Path.GetFullPath(backupDir);
            string localModsDir = Path.GetFullPath(InstallPaths.ModsDirectory(installDir));
            string? currentProcessPath = Environment.ProcessPath is { Length: > 0 } p ? Path.GetFullPath(p) : null;

            foreach (string entry in Directory.GetFileSystemEntries(installDir))
            {
                string fullEntry = Path.GetFullPath(entry);
                if (string.Equals(fullEntry, stagingDir, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(fullEntry, extractDir, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(fullEntry, fullBackupDir, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(fullEntry, localModsDir, StringComparison.OrdinalIgnoreCase)
                    || (currentProcessPath is not null && string.Equals(fullEntry, currentProcessPath, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                string name = Path.GetFileName(entry);
                string dest = Path.Combine(backupDir, name);
                if (Directory.Exists(entry))
                {
                    Directory.Move(entry, dest);
                }
                else
                {
                    File.Move(entry, dest, overwrite: true);
                }
            }
        });
    }

    /// <summary>Moves extracted files from <paramref name="extractDir"/> into <paramref name="installDir"/>.</summary>
    public static void CommitExtracted(string extractDir, string installDir)
    {
        IoRetry.Run(() =>
        {
            string localModsDir = Path.GetFullPath(InstallPaths.ModsDirectory(installDir));
            foreach (string entry in Directory.GetFileSystemEntries(extractDir))
            {
                string name = Path.GetFileName(entry);
                string dest = Path.Combine(installDir, name);
                if (Directory.Exists(entry))
                {
                    if (string.Equals(Path.GetFullPath(dest), localModsDir, StringComparison.OrdinalIgnoreCase) && Directory.Exists(dest))
                    {
                        continue;
                    }

                    if (Directory.Exists(dest))
                    {
                        Directory.Delete(dest, recursive: true);
                    }

                    Directory.Move(entry, dest);
                }
                else
                {
                    File.Move(entry, dest, overwrite: true);
                }
            }
        });
    }

    /// <summary>Restores <paramref name="backupDir"/> into <paramref name="installDir"/> on deployment failure.</summary>
    public static void Rollback(string installDir, string backupDir)
    {
        if (!Directory.Exists(backupDir))
        {
            return;
        }

        IoRetry.Run(() =>
        {
            string stagingDir = Path.GetFullPath(InstallPaths.StagingDirectory(installDir));
            string extractDir = Path.GetFullPath(InstallPaths.ExtractDirectory(installDir));
            string fullBackupDir = Path.GetFullPath(backupDir);
            string localModsDir = Path.GetFullPath(InstallPaths.ModsDirectory(installDir));
            string? currentProcessPath = Environment.ProcessPath is { Length: > 0 } p ? Path.GetFullPath(p) : null;

            foreach (string entry in Directory.GetFileSystemEntries(installDir))
            {
                string fullEntry = Path.GetFullPath(entry);
                if (string.Equals(fullEntry, stagingDir, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(fullEntry, extractDir, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(fullEntry, fullBackupDir, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(fullEntry, localModsDir, StringComparison.OrdinalIgnoreCase)
                    || (currentProcessPath is not null && string.Equals(fullEntry, currentProcessPath, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                if (Directory.Exists(entry))
                {
                    DeleteDirectory(entry);
                }
                else
                {
                    DeleteFile(entry);
                }
            }

            foreach (string entry in Directory.GetFileSystemEntries(backupDir))
            {
                string name = Path.GetFileName(entry);
                string dest = Path.Combine(installDir, name);
                if (Directory.Exists(entry))
                {
                    Directory.Move(entry, dest);
                }
                else
                {
                    File.Move(entry, dest, overwrite: true);
                }
            }

            DeleteDirectory(backupDir);
        });
    }

    /// <summary>Copies the running executable into <paramref name="installDir"/> under <paramref name="targetFileName"/>.</summary>
    public static string CopyRunningBinary(string installDir, string targetFileName)
    {
        string targetPath = Path.Combine(installDir, targetFileName);
        string? currentPath = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(currentPath)
            && File.Exists(currentPath)
            && !string.Equals(Path.GetFullPath(currentPath), Path.GetFullPath(targetPath), StringComparison.OrdinalIgnoreCase))
        {
            File.Copy(currentPath, targetPath, overwrite: true);
        }

        return targetPath;
    }

    /// <summary>Best-effort recursive directory deletion.</summary>
    public static void DeleteDirectory(string directoryPath)
    {
        try
        {
            if (Directory.Exists(directoryPath))
            {
                Directory.Delete(directoryPath, recursive: true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Best-effort single file deletion.</summary>
    public static void DeleteFile(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
