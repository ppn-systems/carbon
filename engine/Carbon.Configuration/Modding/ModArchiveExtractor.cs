// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Globalization;
using System.IO;
using System.IO.Compression;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Safely unpacks <c>.zip</c> / <c>.cpack</c> community mod archives into a content-hashed cache directory while
/// enforcing entry count, streaming size caps, allowlisted extensions, and zip-slip path containment (ADR-069).
/// </summary>
public static class ModArchiveExtractor
{
    private const string SentinelFileName = ".extract-complete";
    private const int CopyBufferSize = 81920;

    private static readonly FrozenSet<string> s_allowedExtensions = new[]
    {
        ".json",
        ".ini",
        ".ogg",
        ".png",
        ".txt",
        ".md",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Returns <see langword="true"/> when <paramref name="extension"/> is permitted inside community mod packs.</summary>
    public static bool IsAllowedExtension(string? extension) =>
        !string.IsNullOrEmpty(extension) && s_allowedExtensions.Contains(extension);

    /// <summary>
    /// Extracts <paramref name="archivePath"/> under <paramref name="cacheRoot"/> when not already cached, returning
    /// the verified extracted root directory path.
    /// </summary>
    public static string Extract(string archivePath, string cacheRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(archivePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(cacheRoot);

        FileInfo info = new(archivePath);
        if (!info.Exists)
        {
            throw new FileNotFoundException($"Mod archive '{archivePath}' was not found.", archivePath);
        }

        if (info.Length > ModPackFormat.MaxArchiveUncompressedBytes)
        {
            throw new InvalidDataException($"Mod archive '{Path.GetFileName(archivePath)}' exceeds 32 MiB compressed size cap.");
        }

        byte[] archiveBytes = File.ReadAllBytes(archivePath);
        ulong hash = ConfigContentHash.Compute(archiveBytes);
        string stem = Path.GetFileNameWithoutExtension(archivePath);
        string targetRoot = Path.GetFullPath(Path.Combine(cacheRoot, $"{stem}_{hash:x16}"));
        string sentinel = Path.Combine(targetRoot, SentinelFileName);
        if (File.Exists(sentinel))
        {
            return targetRoot;
        }

        if (Directory.Exists(targetRoot))
        {
            Directory.Delete(targetRoot, recursive: true);
        }

        _ = Directory.CreateDirectory(targetRoot);
        string targetPrefix = targetRoot.EndsWith(Path.DirectorySeparatorChar)
            ? targetRoot
            : targetRoot + Path.DirectorySeparatorChar;
        StringComparison pathComparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        using MemoryStream ms = new(archiveBytes, writable: false);
        using ZipArchive zip = new(ms, ZipArchiveMode.Read, leaveOpen: false);
        if (zip.Entries.Count > ModPackFormat.MaxArchiveEntries)
        {
            throw new InvalidDataException($"Mod archive '{Path.GetFileName(archivePath)}' exceeds max {ModPackFormat.MaxArchiveEntries} entries.");
        }

        long totalBytes = 0;
        byte[] buffer = new byte[CopyBufferSize];
        string archiveName = Path.GetFileName(archivePath);

        for (int i = 0; i < zip.Entries.Count; i++)
        {
            ZipArchiveEntry entry = zip.Entries[i];
            if (string.IsNullOrEmpty(entry.Name))
            {
                continue;
            }

            if (entry.Length < 0 || totalBytes + entry.Length > ModPackFormat.MaxArchiveUncompressedBytes)
            {
                throw new InvalidDataException($"Mod archive '{archiveName}' exceeds 32 MiB uncompressed size cap.");
            }

            string ext = Path.GetExtension(entry.Name);
            if (!s_allowedExtensions.Contains(ext))
            {
                throw new InvalidDataException($"Mod archive '{archiveName}' contains disallowed file type '{entry.FullName}'.");
            }

            string destPath = Path.GetFullPath(Path.Combine(targetRoot, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
            if (!destPath.StartsWith(targetPrefix, pathComparison))
            {
                throw new InvalidDataException($"Mod archive '{archiveName}' attempted path traversal '{entry.FullName}'.");
            }

            string? parentDir = Path.GetDirectoryName(destPath);
            if (!string.IsNullOrEmpty(parentDir))
            {
                _ = Directory.CreateDirectory(parentDir);
            }

            // Copy while counting actual decompressed bytes to defeat spoofed ZIP length headers.
            using Stream entryStream = entry.Open();
            using FileStream output = new(destPath, FileMode.Create, FileAccess.Write, FileShare.None);
            int read;
            while ((read = entryStream.Read(buffer, 0, buffer.Length)) > 0)
            {
                totalBytes += read;
                if (totalBytes > ModPackFormat.MaxArchiveUncompressedBytes)
                {
                    throw new InvalidDataException($"Mod archive '{archiveName}' exceeds 32 MiB uncompressed size cap.");
                }

                output.Write(buffer, 0, read);
            }
        }

        File.WriteAllText(sentinel, hash.ToString("x16", CultureInfo.InvariantCulture));
        return targetRoot;
    }
}
