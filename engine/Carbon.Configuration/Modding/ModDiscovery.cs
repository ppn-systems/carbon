// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Discovers, unpacks (with archive sandboxing), validates, and topologically orders community mod packs from <c>mods/</c>
/// (ADR-069, ADR-071).
/// </summary>
public static class ModDiscovery
{
    /// <summary>Manifest filename expected inside each mod pack root.</summary>
    public const string ManifestFileName = "mod.json";

    /// <summary>Optional toggle and load-order file inside <c>mods/</c>.</summary>
    public const string ToggleFileName = "mods.json";

    /// <summary>Optional pack icon PNG filename inside each mod pack root (<c>64x64</c> recommended).</summary>
    public const string PackIconFileName = "pack.png";

    /// <summary>Maximum allowed size for <c>pack.png</c> (256 KiB).</summary>
    public const int MaxPackIconBytes = 256 * 1024;

    /// <summary>Maximum allowed total uncompressed bytes per <c>.zip</c> / <c>.cpack</c> mod archive (32 MiB).</summary>
    public const long MaxArchiveUncompressedBytes = 32L * 1024L * 1024L;

    /// <summary>Maximum allowed entries per mod archive.</summary>
    public const int MaxArchiveEntries = 512;

    /// <summary>
    /// Scans <paramref name="modsDirectory"/> for unpacked mod directories (<c>*/mod.json</c>) and <c>.zip</c>/<c>.cpack</c>
    /// archives, returning active packs sorted deterministically by dependency topology, optional <c>mods.json</c>
    /// priority overrides, and <see cref="ModManifest.LoadOrder"/>.
    /// Returns an empty list if <paramref name="modsDirectory"/> does not exist.
    /// </summary>
    public static IReadOnlyList<ModPack> Discover(string? modsDirectory, string? archiveCacheRoot = null)
    {
        if (string.IsNullOrWhiteSpace(modsDirectory) || !Directory.Exists(modsDirectory))
        {
            return [];
        }

        string fullModsDir = Path.GetFullPath(modsDirectory);
        ModToggleDocument toggle = ModToggleStore.Read(fullModsDir);
        FrozenSet<string> disabled = toggle.DisabledMods.Count == 0
            ? FrozenSet<string>.Empty
            : toggle.DisabledMods.ToFrozenSet(StringComparer.Ordinal);
        IReadOnlyDictionary<string, int>? priorityOverrides = ModToggleStore.BuildPriorityOverrides(toggle);

        string cacheRoot = string.IsNullOrWhiteSpace(archiveCacheRoot)
            ? Path.Combine(fullModsDir, ".cache")
            : Path.GetFullPath(archiveCacheRoot);

        List<ModPack> all = ScanAllPacks(fullModsDir, cacheRoot);
        List<ModPack> active = new(all.Count);
        for (int i = 0; i < all.Count; i++)
        {
            ModPack pack = all[i];
            if (pack.Manifest.Enabled && !disabled.Contains(pack.Manifest.Id))
            {
                active.Add(pack);
            }
        }

        return ModDependencySorter.Sort(CollectionsMarshal.AsSpan(active), priorityOverrides);
    }

    /// <summary>
    /// Scans <paramref name="modsDirectory"/> and returns every valid mod pack (enabled packs first in effective
    /// load order, followed by disabled packs) for Settings UI presentation (ADR-071).
    /// </summary>
    public static DiscoveredModEntry[] DiscoverAll(string? modsDirectory, string? archiveCacheRoot = null)
    {
        if (string.IsNullOrWhiteSpace(modsDirectory) || !Directory.Exists(modsDirectory))
        {
            return [];
        }

        string fullModsDir = Path.GetFullPath(modsDirectory);
        ModToggleDocument toggle = ModToggleStore.Read(fullModsDir);
        FrozenSet<string> disabledSet = toggle.DisabledMods.Count == 0
            ? FrozenSet<string>.Empty
            : toggle.DisabledMods.ToFrozenSet(StringComparer.Ordinal);
        IReadOnlyDictionary<string, int>? priorityOverrides = ModToggleStore.BuildPriorityOverrides(toggle);

        string cacheRoot = string.IsNullOrWhiteSpace(archiveCacheRoot)
            ? Path.Combine(fullModsDir, ".cache")
            : Path.GetFullPath(archiveCacheRoot);

        List<ModPack> all = ScanAllPacks(fullModsDir, cacheRoot);
        List<ModPack> enabled = new(all.Count);
        List<ModPack> disabled = new(all.Count);
        for (int i = 0; i < all.Count; i++)
        {
            ModPack pack = all[i];
            if (pack.Manifest.Enabled && !disabledSet.Contains(pack.Manifest.Id))
            {
                enabled.Add(pack);
            }
            else
            {
                disabled.Add(pack);
            }
        }

        ModPack[] orderedEnabled;
        try
        {
            orderedEnabled = ModDependencySorter.Sort(CollectionsMarshal.AsSpan(enabled), priorityOverrides);
        }
        catch (InvalidDataException)
        {
            enabled.Sort((a, b) => ModDependencySorter.CompareByPriority(a, b, priorityOverrides));
            orderedEnabled = [.. enabled];
        }

        disabled.Sort((a, b) => ModDependencySorter.CompareByPriority(a, b, priorityOverrides));

        List<DiscoveredModEntry> entries = new(orderedEnabled.Length + disabled.Count);
        for (int i = 0; i < orderedEnabled.Length; i++)
        {
            entries.Add(ToDiscoveredEntry(orderedEnabled[i], isEnabled: true));
        }

        for (int i = 0; i < disabled.Count; i++)
        {
            entries.Add(ToDiscoveredEntry(disabled[i], isEnabled: false));
        }

        return [.. entries];
    }

    private static List<ModPack> ScanAllPacks(string fullModsDir, string cacheRoot)
    {
        List<ModPack> packs = [];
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

            AddScannedPack(dir, isArchive: false, archivePath: null, seenIds, packs);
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

            AddScannedPack(extractedRoot, isArchive: true, archivePath, seenIds, packs);
        }

        return packs;
    }

    private static void AddScannedPack(
        string rootDir,
        bool isArchive,
        string? archivePath,
        HashSet<string> seenIds,
        List<ModPack> destination)
    {
        string manifestPath = Path.Combine(rootDir, ManifestFileName);
        ModManifest manifest = ModManifest.LoadFromJson(File.ReadAllText(manifestPath), manifestPath);
        if (!seenIds.Add(manifest.Id))
        {
            throw new InvalidDataException($"Duplicate mod id '{manifest.Id}' discovered in '{rootDir}'.");
        }

        destination.Add(ModLayoutScanner.Scan(manifest, rootDir, isArchive, archivePath));
    }

    private static DiscoveredModEntry ToDiscoveredEntry(ModPack pack, bool isEnabled)
    {
        bool hasConfig = pack.ConfigFiles.Count > 0;
        bool hasAssets = pack.ArtDirectory is not null
            || pack.AudioDirectory is not null
            || pack.VfxDirectory is not null
            || pack.LocalizationDirectory is not null;
        bool hasScripts = pack.ScriptFiles.Count > 0;
        return new DiscoveredModEntry(
            pack.Manifest,
            isEnabled,
            hasConfig,
            hasAssets,
            hasScripts,
            pack.IsArchive,
            pack.RootDirectory,
            pack.PackIconPath);
    }
}
