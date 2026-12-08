// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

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
        FrozenSet<string> disabled = ModToggleReader.ReadDisabledIds(fullModsDir);
        string cacheRoot = string.IsNullOrWhiteSpace(archiveCacheRoot)
            ? Path.Combine(fullModsDir, ".cache")
            : Path.GetFullPath(archiveCacheRoot);

        List<ModPackEntry> candidates = [];
        HashSet<string> seenIds = new(StringComparer.Ordinal);

        string[] subDirs = Directory.GetDirectories(fullModsDir);
        Array.Sort(subDirs, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < subDirs.Length; i++)
        {
            string dir = subDirs[i];
            if (Path.GetFileName(dir).StartsWith('.') || !File.Exists(Path.Combine(dir, ManifestFileName)))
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
            string extractedRoot = ModArchiveExtractor.Extract(archivePath, cacheRoot);
            if (!File.Exists(Path.Combine(extractedRoot, ManifestFileName)))
            {
                throw new InvalidDataException($"Mod archive '{Path.GetFileName(archivePath)}' does not contain a root {ManifestFileName}.");
            }

            TryAddCandidate(extractedRoot, isArchive: true, archivePath, disabled, seenIds, candidates);
        }

        return ModDependencySorter.Sort(CollectionsMarshal.AsSpan(candidates));
    }

    private static void TryAddCandidate(
        string rootDir,
        bool isArchive,
        string? archivePath,
        FrozenSet<string> disabled,
        HashSet<string> seenIds,
        List<ModPackEntry> destination)
    {
        string manifestPath = Path.Combine(rootDir, ManifestFileName);
        ModManifest manifest = ModManifest.LoadFromJson(File.ReadAllText(manifestPath), manifestPath);
        if (!seenIds.Add(manifest.Id))
        {
            throw new InvalidDataException($"Duplicate mod id '{manifest.Id}' discovered in '{rootDir}'.");
        }

        if (!manifest.Enabled || disabled.Contains(manifest.Id))
        {
            return;
        }

        destination.Add(ModPackLayoutScanner.Scan(manifest, rootDir, isArchive, archivePath));
    }
}
