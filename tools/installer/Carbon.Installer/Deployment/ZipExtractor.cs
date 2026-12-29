// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.IO.Compression;

namespace Carbon.Installer.Deployment;

/// <summary>Extracts zip archives while strictly blocking Zip-Slip path traversal.</summary>
public sealed class ZipExtractor : IArchiveExtractor
{
    /// <inheritdoc />
    public void Extract(string archivePath, string destinationDir)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(archivePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationDir);

        _ = Directory.CreateDirectory(destinationDir);
        string extractRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destinationDir)) + Path.DirectorySeparatorChar;

        using ZipArchive archive = ZipFile.OpenRead(archivePath);
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string destinationPath = Path.GetFullPath(Path.Combine(destinationDir, entry.FullName));
            if (!destinationPath.StartsWith(extractRoot, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"Archive entry '{entry.FullName}' escapes target directory.");
            }

            if (string.IsNullOrEmpty(entry.Name))
            {
                _ = Directory.CreateDirectory(destinationPath);
                continue;
            }

            string? parentDir = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(parentDir))
            {
                _ = Directory.CreateDirectory(parentDir);
            }

            entry.ExtractToFile(destinationPath, overwrite: true);
        }
    }
}
