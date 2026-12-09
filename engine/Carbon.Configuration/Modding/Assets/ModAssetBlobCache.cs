// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;
using Carbon.Contracts.Config;

namespace Carbon.Configuration.Modding.Assets;

/// <summary>
/// Content-addressed on-disk blob cache (<c>&lt;cacheRoot&gt;/blobs/&lt;hash&gt;.bin</c>) and isolated per-session
/// resource-pack materializer for server-synced mod assets (ADR-071).
/// </summary>
public sealed class ModAssetBlobCache
{
    private const string BlobsFolderName = "blobs";
    private const string SessionsFolderName = "sessions";

    private readonly string _cacheRoot;
    private readonly string _blobsDirectory;
    private readonly string _sessionsDirectory;

    /// <summary>Initializes a new instance of the <see cref="ModAssetBlobCache"/> class.</summary>
    public ModAssetBlobCache(string cacheDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cacheDirectory);
        _cacheRoot = Path.GetFullPath(cacheDirectory);
        _blobsDirectory = Path.Combine(_cacheRoot, BlobsFolderName);
        _sessionsDirectory = Path.Combine(_cacheRoot, SessionsFolderName);
    }

    /// <summary>Gets the root cache directory.</summary>
    public string CacheDirectory => _cacheRoot;

    /// <summary>Checks whether a verified blob matching <paramref name="entry"/> exists in cache.</summary>
    public bool ContainsVerified(in ModAssetManifestEntry entry) =>
        this.TryReadVerified(entry.ContentHash, entry.ByteLength, out _);

    /// <summary>Tries to read a verified blob matching <paramref name="contentHash"/> and <paramref name="expectedLength"/>.</summary>
    public bool TryReadVerified(ulong contentHash, int expectedLength, [NotNullWhen(true)] out byte[]? bytes)
    {
        string blobPath = this.BlobPath(contentHash);
        try
        {
            if (!File.Exists(blobPath))
            {
                bytes = null;
                return false;
            }

            byte[] data = File.ReadAllBytes(blobPath);
            if (data.Length != expectedLength || ConfigContentHash.Compute(data) != contentHash)
            {
                bytes = null;
                return false;
            }

            bytes = data;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            bytes = null;
            return false;
        }
    }

    /// <summary>Verifies <paramref name="bytes"/> against <paramref name="expectedHash"/> and writes the blob atomically.</summary>
    public bool SaveVerified(ulong expectedHash, ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length > ConfigProtocolLimits.MaxAssetFileBytes || ConfigContentHash.Compute(bytes) != expectedHash)
        {
            return false;
        }

        _ = Directory.CreateDirectory(_blobsDirectory);
        string dest = this.BlobPath(expectedHash);
        string temp = $"{dest}.{Guid.NewGuid():N}.tmp";
        bool moved = false;
        try
        {
            using (FileStream stream = new(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
            }

            const int maxAttempts = 16;
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                try
                {
                    File.Move(temp, dest, overwrite: true);
                    moved = true;
                    break;
                }
                catch (Exception ex) when ((ex is UnauthorizedAccessException or IOException) && attempt < maxAttempts - 1)
                {
                    if (attempt < 4)
                    {
                        _ = Thread.Yield();
                    }
                    else
                    {
                        Thread.Sleep(Math.Min(attempt, 10));
                    }
                }
            }

            return moved;
        }
        finally
        {
            if (!moved && File.Exists(temp))
            {
                try
                {
                    File.Delete(temp);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                }
            }
        }
    }

    /// <summary>
    /// Materializes a verified snapshot into a fresh temporary session folder under <c>sessions/</c> and returns
    /// ordered category directories matching server load order.
    /// </summary>
    public SyncedServerModAssets MaterializeSessionPack(
        uint manifestVersion,
        IReadOnlyList<ServerModSummary> mods,
        IReadOnlyList<ModAssetManifestEntry> entries,
        Dictionary<string, byte[]>? inMemoryBytes = null)
    {
        ArgumentNullException.ThrowIfNull(mods);
        ArgumentNullException.ThrowIfNull(entries);

        if (entries.Count == 0)
        {
            return new SyncedServerModAssets(manifestVersion, [.. mods], null, [], [], [], []);
        }

        _ = Directory.CreateDirectory(_sessionsDirectory);
        string sessionRoot = Path.GetFullPath(Path.Combine(_sessionsDirectory, Guid.NewGuid().ToString("N")));
        _ = Directory.CreateDirectory(sessionRoot);
        string rootPrefix = sessionRoot.EndsWith(Path.DirectorySeparatorChar)
            ? sessionRoot
            : sessionRoot + Path.DirectorySeparatorChar;
        StringComparison pathComp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        Dictionary<string, HashSet<string>> categoriesByMod = new(mods.Count, StringComparer.Ordinal);
        for (int i = 0; i < entries.Count; i++)
        {
            ModAssetManifestEntry entry = entries[i];
            if (!ModAssetPath.TryParse(entry.Path, out string modId, out string category, out string relativePath))
            {
                CleanupDirectory(sessionRoot);
                throw new InvalidDataException($"Cannot materialize unsafe mod asset path '{entry.Path}'.");
            }

            byte[]? payload;
            if (inMemoryBytes is not null && inMemoryBytes.TryGetValue(entry.Path, out byte[]? mem) &&
                mem.Length == entry.ByteLength && ConfigContentHash.Compute(mem) == entry.ContentHash)
            {
                payload = mem;
            }
            else if (!this.TryReadVerified(entry.ContentHash, entry.ByteLength, out payload))
            {
                CleanupDirectory(sessionRoot);
                throw new InvalidDataException($"Verified blob missing for '{entry.Path}'.");
            }

            string targetPath = Path.GetFullPath(Path.Combine(
                sessionRoot,
                modId,
                "assets",
                category,
                relativePath.Replace('/', Path.DirectorySeparatorChar)));
            if (!targetPath.StartsWith(rootPrefix, pathComp))
            {
                CleanupDirectory(sessionRoot);
                throw new InvalidDataException($"Asset path '{entry.Path}' escapes session directory.");
            }

            string? parentDir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(parentDir))
            {
                _ = Directory.CreateDirectory(parentDir);
            }

            File.WriteAllBytes(targetPath, payload);
            if (!categoriesByMod.TryGetValue(modId, out HashSet<string>? modCats))
            {
                modCats = new HashSet<string>(StringComparer.Ordinal);
                categoriesByMod[modId] = modCats;
            }

            _ = modCats.Add(category);
        }

        List<string> artDirs = [];
        List<string> audioDirs = [];
        List<string> vfxDirs = [];
        List<string> locDirs = [];
        for (int i = 0; i < mods.Count; i++)
        {
            string modId = mods[i].Id;
            if (!categoriesByMod.TryGetValue(modId, out HashSet<string>? cats))
            {
                continue;
            }

            string assetsRoot = Path.Combine(sessionRoot, modId, "assets");
            if (cats.Contains(ModAssetPath.CategoryArt))
            {
                artDirs.Add(Path.Combine(assetsRoot, ModAssetPath.CategoryArt));
            }

            if (cats.Contains(ModAssetPath.CategoryAudio))
            {
                audioDirs.Add(Path.Combine(assetsRoot, ModAssetPath.CategoryAudio));
            }

            if (cats.Contains(ModAssetPath.CategoryVfx))
            {
                vfxDirs.Add(Path.Combine(assetsRoot, ModAssetPath.CategoryVfx));
            }

            if (cats.Contains(ModAssetPath.CategoryLocalization))
            {
                locDirs.Add(Path.Combine(assetsRoot, ModAssetPath.CategoryLocalization));
            }
        }

        return new SyncedServerModAssets(
            manifestVersion,
            [.. mods],
            sessionRoot,
            artDirs,
            audioDirs,
            vfxDirs,
            locDirs);
    }

    /// <summary>Deletes a temporary session directory on disconnect or replacement.</summary>
    public static void CleanupDirectory(string? sessionDirectory)
    {
        if (string.IsNullOrWhiteSpace(sessionDirectory) || !Directory.Exists(sessionDirectory))
        {
            return;
        }

        try
        {
            Directory.Delete(sessionDirectory, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Removes leftover temporary session directories from prior runs.</summary>
    public void PruneOrphanedSessions()
    {
        if (!Directory.Exists(_sessionsDirectory))
        {
            return;
        }

        try
        {
            string[] dirs = Directory.GetDirectories(_sessionsDirectory);
            for (int i = 0; i < dirs.Length; i++)
            {
                CleanupDirectory(dirs[i]);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private string BlobPath(ulong contentHash) =>
        Path.Combine(_blobsDirectory, $"{contentHash:x16}.bin");
}
