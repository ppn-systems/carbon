// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using Carbon.Contracts.Config;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Discovers, unpacks (with archive sandboxing), validates, and topologically orders community mod packs from <c>mods/</c> (ADR-069).
/// </summary>
public static class ModPackDiscovery
{
    /// <summary>Manifest filename expected inside each mod pack root.</summary>
    public const string ManifestFileName = "mod.json";

    /// <summary>Optional toggle file inside <c>mods/</c>.</summary>
    public const string ToggleFileName = "mods.json";

    /// <summary>Maximum allowed total uncompressed bytes per <c>.zip</c> / <c>.cpack</c> mod archive (32 MiB).</summary>
    public const long MaxArchiveUncompressedBytes = 32L * 1024L * 1024L;

    /// <summary>Maximum allowed entries per mod archive.</summary>
    public const int MaxArchiveEntries = 512;

    private const string SentinelFileName = ".extract-complete";

    private static readonly FrozenSet<string> s_allowedExtensions = new[]
    {
        ".json",
        ".ini",
        ".ogg",
        ".png",
        ".txt",
        ".md",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Scans <paramref name="modsDirectory"/> for unpacked mod directories (<c>*/mod.json</c>) and <c>.zip</c>/<c>.cpack</c>
    /// archives, returning active packs sorted deterministically by dependency topology and <see cref="ModManifest.LoadOrder"/>.
    /// Returns an empty list if <paramref name="modsDirectory"/> does not exist.
    /// </summary>
    public static IReadOnlyList<ModPackEntry> Discover(string? modsDirectory, string? archiveCacheRoot = null)
    {
        if (string.IsNullOrWhiteSpace(modsDirectory) || !Directory.Exists(modsDirectory))
        {
            return [];
        }

        string fullModsDir = Path.GetFullPath(modsDirectory);
        HashSet<string> disabled = LoadDisabledIds(fullModsDir);
        string cacheRoot = string.IsNullOrWhiteSpace(archiveCacheRoot)
            ? Path.Combine(fullModsDir, ".cache")
            : Path.GetFullPath(archiveCacheRoot);

        List<Candidate> candidates = [];
        HashSet<string> seenIds = new(StringComparer.Ordinal);

        string[] subDirs = Directory.GetDirectories(fullModsDir);
        Array.Sort(subDirs, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < subDirs.Length; i++)
        {
            string dir = subDirs[i];
            string dirName = Path.GetFileName(dir);
            if (dirName.StartsWith('.'))
            {
                continue;
            }

            string manifestPath = Path.Combine(dir, ManifestFileName);
            if (!File.Exists(manifestPath))
            {
                continue;
            }

            TryAddCandidate(dir, isArchive: false, archivePath: null, disabled, seenIds, candidates);
        }

        List<string> archives = [];
        archives.AddRange(Directory.GetFiles(fullModsDir, "*.zip", SearchOption.TopDirectoryOnly));
        archives.AddRange(Directory.GetFiles(fullModsDir, "*.cpack", SearchOption.TopDirectoryOnly));
        archives.Sort(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < archives.Count; i++)
        {
            string archivePath = archives[i];
            string extractedRoot = ExtractArchiveSafely(archivePath, cacheRoot);
            if (!File.Exists(Path.Combine(extractedRoot, ManifestFileName)))
            {
                throw new InvalidDataException($"Mod archive '{Path.GetFileName(archivePath)}' does not contain a root {ManifestFileName}.");
            }

            TryAddCandidate(extractedRoot, isArchive: true, archivePath, disabled, seenIds, candidates);
        }

        return TopologicalSort(candidates);
    }

    private static HashSet<string> LoadDisabledIds(string modsDir)
    {
        HashSet<string> disabled = new(StringComparer.Ordinal);
        string togglePath = Path.Combine(modsDir, ToggleFileName);
        if (!File.Exists(togglePath))
        {
            return disabled;
        }

        try
        {
            ModsToggleDocument? doc = JsonSerializer.Deserialize(File.ReadAllText(togglePath), ModdingJsonContext.Default.ModsToggleDocument);
            if (doc is not null)
            {
                for (int i = 0; i < doc.DisabledMods.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(doc.DisabledMods[i]))
                    {
                        _ = disabled.Add(doc.DisabledMods[i].Trim());
                    }
                }
            }
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid {ToggleFileName}: {ex.Message}", ex);
        }

        return disabled;
    }

    private static void TryAddCandidate(
        string rootDir,
        bool isArchive,
        string? archivePath,
        HashSet<string> disabled,
        HashSet<string> seenIds,
        List<Candidate> destination)
    {
        string manifestPath = Path.Combine(rootDir, ManifestFileName);
        ModManifest manifest;
        try
        {
            manifest = JsonSerializer.Deserialize(File.ReadAllText(manifestPath), ModdingJsonContext.Default.ModManifest)
                ?? throw new InvalidDataException($"Mod manifest '{manifestPath}' deserialized to null.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Malformed mod manifest '{manifestPath}': {ex.Message}", ex);
        }

        manifest.Validate();
        if (!seenIds.Add(manifest.Id))
        {
            throw new InvalidDataException($"Duplicate mod id '{manifest.Id}' discovered in '{rootDir}'.");
        }

        if (!manifest.Enabled || disabled.Contains(manifest.Id))
        {
            return;
        }

        ModPackEntry entry = BuildEntry(manifest, rootDir, isArchive, archivePath);
        destination.Add(new Candidate(entry));
    }

    private static ModPackEntry BuildEntry(ModManifest manifest, string rootDir, bool isArchive, string? archivePath)
    {
        Dictionary<string, string> configFiles = new(StringComparer.Ordinal);
        string configDir = Path.Combine(rootDir, "config");
        if (Directory.Exists(configDir))
        {
            string[] files = Directory.GetFiles(configDir, "*.json", SearchOption.TopDirectoryOnly);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < files.Length; i++)
            {
                string docName = Path.GetFileNameWithoutExtension(files[i]);
                if (!ConfigDocumentName.IsValid(docName))
                {
                    throw new InvalidDataException($"Mod '{manifest.Id}' contains invalid config document name '{files[i]}'.");
                }

                configFiles[docName] = files[i];
            }
        }

        string? artDir = OptionalSubdir(rootDir, "assets", "art");
        string? audioDir = OptionalSubdir(rootDir, "assets", "audio");
        string? vfxDir = OptionalSubdir(rootDir, "assets", "vfx");
        string? locDir = OptionalSubdir(rootDir, "assets", "localization");

        List<string> scripts = [];
        string scriptsDir = Path.Combine(rootDir, "scripts");
        if (Directory.Exists(scriptsDir))
        {
            string[] scriptFiles = Directory.GetFiles(scriptsDir, "*.script.json", SearchOption.TopDirectoryOnly);
            Array.Sort(scriptFiles, StringComparer.OrdinalIgnoreCase);
            scripts.AddRange(scriptFiles);
        }

        return new ModPackEntry(
            manifest,
            rootDir,
            isArchive,
            archivePath,
            configFiles,
            artDir,
            audioDir,
            vfxDir,
            locDir,
            scripts);
    }

    private static string? OptionalSubdir(string rootDir, string part1, string part2)
    {
        string path = Path.Combine(rootDir, part1, part2);
        return Directory.Exists(path) ? path : null;
    }

    private static IReadOnlyList<ModPackEntry> TopologicalSort(List<Candidate> candidates)
    {
        if (candidates.Count == 0)
        {
            return [];
        }

        Dictionary<string, Candidate> byId = new(candidates.Count, StringComparer.Ordinal);
        for (int i = 0; i < candidates.Count; i++)
        {
            byId[candidates[i].Entry.Manifest.Id] = candidates[i];
        }

        for (int i = 0; i < candidates.Count; i++)
        {
            ModManifest manifest = candidates[i].Entry.Manifest;
            for (int d = 0; d < manifest.Dependencies.Length; d++)
            {
                string depId = manifest.Dependencies[d];
                if (!byId.ContainsKey(depId))
                {
                    throw new InvalidDataException($"Mod '{manifest.Id}' requires dependency '{depId}' which is missing or disabled.");
                }
            }
        }

        candidates.Sort(static (a, b) =>
        {
            int cmp = a.Entry.Manifest.LoadOrder.CompareTo(b.Entry.Manifest.LoadOrder);
            return cmp != 0 ? cmp : string.Compare(a.Entry.Manifest.Id, b.Entry.Manifest.Id, StringComparison.Ordinal);
        });

        List<ModPackEntry> sorted = new(candidates.Count);
        Dictionary<string, int> state = new(candidates.Count, StringComparer.Ordinal); // 1 = visiting, 2 = visited
        for (int i = 0; i < candidates.Count; i++)
        {
            Visit(candidates[i].Entry.Manifest.Id, byId, state, sorted);
        }

        return sorted;
    }

    private static void Visit(
        string id,
        Dictionary<string, Candidate> byId,
        Dictionary<string, int> state,
        List<ModPackEntry> sorted)
    {
        if (state.TryGetValue(id, out int s))
        {
            if (s == 1)
            {
                throw new InvalidDataException($"Circular mod dependency detected involving '{id}'.");
            }

            return;
        }

        state[id] = 1;
        ModPackEntry entry = byId[id].Entry;
        string[] deps = entry.Manifest.Dependencies;
        for (int i = 0; i < deps.Length; i++)
        {
            Visit(deps[i], byId, state, sorted);
        }

        state[id] = 2;
        sorted.Add(entry);
    }

    private static string ExtractArchiveSafely(string archivePath, string cacheRoot)
    {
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

        using MemoryStream ms = new(archiveBytes, writable: false);
        using ZipArchive zip = new(ms, ZipArchiveMode.Read, leaveOpen: false);
        if (zip.Entries.Count > MaxArchiveEntries)
        {
            throw new InvalidDataException($"Mod archive '{Path.GetFileName(archivePath)}' exceeds max {MaxArchiveEntries} entries.");
        }

        long totalBytes = 0;
        for (int i = 0; i < zip.Entries.Count; i++)
        {
            ZipArchiveEntry entry = zip.Entries[i];
            if (string.IsNullOrEmpty(entry.Name))
            {
                continue;
            }

            totalBytes += entry.Length;
            if (totalBytes > MaxArchiveUncompressedBytes)
            {
                throw new InvalidDataException($"Mod archive '{Path.GetFileName(archivePath)}' exceeds 32 MiB uncompressed size cap.");
            }

            string ext = Path.GetExtension(entry.Name);
            if (!s_allowedExtensions.Contains(ext))
            {
                throw new InvalidDataException($"Mod archive '{Path.GetFileName(archivePath)}' contains disallowed file type '{entry.FullName}'.");
            }

            string destPath = Path.GetFullPath(Path.Combine(targetRoot, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
            if (!destPath.StartsWith(targetPrefix, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"Mod archive '{Path.GetFileName(archivePath)}' attempted path traversal '{entry.FullName}'.");
            }

            string? parentDir = Path.GetDirectoryName(destPath);
            if (!string.IsNullOrEmpty(parentDir))
            {
                _ = Directory.CreateDirectory(parentDir);
            }

            entry.ExtractToFile(destPath, overwrite: true);
        }

        File.WriteAllText(sentinel, hash.ToString("x16", CultureInfo.InvariantCulture));
        return targetRoot;
    }

    private readonly record struct Candidate(ModPackEntry Entry);
}
