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
    /// <see cref="Discover"/> for a client, which has to start whatever is in <c>mods/</c>: a pack that cannot be used
    /// is left out with the packs that need it, and named in <paramref name="leftOut"/>. <paramref name="check"/> throws
    /// <see cref="InvalidDataException"/> for a pack whose contents the client cannot read. A server uses
    /// <see cref="Discover"/>, which refuses instead.
    /// </summary>
    public static IReadOnlyList<ModPack> DiscoverAvailable(
        string? modsDirectory,
        ICollection<ModLeftOut>? leftOut = null,
        string? archiveCacheRoot = null,
        Action<ModPack>? check = null)
    {
        _ = DiscoverAll(modsDirectory, archiveCacheRoot, leftOut, check, out ModPack[] loadable);
        return loadable;
    }

    /// <summary>
    /// Scans <paramref name="modsDirectory"/> and returns every valid mod pack (enabled packs first in effective
    /// load order, followed by disabled packs) for Settings UI presentation (ADR-071).
    /// </summary>
    public static DiscoveredModEntry[] DiscoverAll(
        string? modsDirectory,
        string? archiveCacheRoot = null,
        ICollection<ModLeftOut>? leftOut = null,
        Action<ModPack>? check = null) =>
        DiscoverAll(modsDirectory, archiveCacheRoot, leftOut, check, out _);

    private static DiscoveredModEntry[] DiscoverAll(
        string? modsDirectory,
        string? archiveCacheRoot,
        ICollection<ModLeftOut>? leftOut,
        Action<ModPack>? check,
        out ModPack[] loadable)
    {
        loadable = [];
        if (string.IsNullOrWhiteSpace(modsDirectory) || !Directory.Exists(modsDirectory))
        {
            return [];
        }

        leftOut ??= [];
        string fullModsDir = Path.GetFullPath(modsDirectory);
        ModToggleDocument toggle;
        try
        {
            toggle = ModToggleStore.Read(fullModsDir);
        }
        catch (Exception ex) when (IsPackFailure(ex))
        {
            leftOut.Add(new ModLeftOut(ToggleFileName, ModLeftOutReason.UnreadableSettings));
            toggle = new ModToggleDocument();
        }

        FrozenSet<string> disabledSet = toggle.DisabledMods.Count == 0
            ? FrozenSet<string>.Empty
            : toggle.DisabledMods.ToFrozenSet(StringComparer.Ordinal);
        IReadOnlyDictionary<string, int>? priorityOverrides = ModToggleStore.BuildPriorityOverrides(toggle);

        string cacheRoot = string.IsNullOrWhiteSpace(archiveCacheRoot)
            ? Path.Combine(fullModsDir, ".cache")
            : Path.GetFullPath(archiveCacheRoot);

        List<ModPack> all = ScanAllPacks(fullModsDir, cacheRoot, leftOut);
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

        // What loads is sorted; the Settings list still shows every enabled pack, so the player can act on it.
        loadable = ModDependencySorter.Sort(CollectionsMarshal.AsSpan(KeepSatisfied(PassingCheck(enabled, check, leftOut), leftOut)), priorityOverrides);
        ModPack[] orderedEnabled;
        if (loadable.Length == enabled.Count)
        {
            orderedEnabled = loadable;
        }
        else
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

    // The packs of `enabled` that `check` accepts; the rest stay listed but do not load.
    private static List<ModPack> PassingCheck(List<ModPack> enabled, Action<ModPack>? check, ICollection<ModLeftOut> leftOut)
    {
        if (check is null)
        {
            return enabled;
        }

        List<ModPack> passing = new(enabled.Count);
        for (int i = 0; i < enabled.Count; i++)
        {
            try
            {
                check(enabled[i]);
                passing.Add(enabled[i]);
            }
            catch (Exception ex) when (IsPackFailure(ex))
            {
                leftOut.Add(new ModLeftOut(enabled[i].Manifest.Id, ModLeftOutReason.Broken));
            }
        }

        return passing;
    }

    // The packs of `enabled` whose dependencies can all load before them.
    private static List<ModPack> KeepSatisfied(List<ModPack> enabled, ICollection<ModLeftOut> leftOut)
    {
        List<ModPack> remaining = [.. enabled];
        HashSet<string> present = new(StringComparer.Ordinal);
        for (bool removed = true; removed;)
        {
            removed = false;
            present.Clear();
            for (int i = 0; i < remaining.Count; i++)
            {
                _ = present.Add(remaining[i].Manifest.Id);
            }

            for (int i = remaining.Count - 1; i >= 0; i--)
            {
                ModManifest manifest = remaining[i].Manifest;
                if (Array.Find(manifest.Dependencies, dep => !present.Contains(dep)) is { } missing)
                {
                    leftOut.Add(new ModLeftOut(manifest.Id, ModLeftOutReason.MissingDependency, missing));
                    remaining.RemoveAt(i);
                    removed = true;
                }
            }
        }

        // Every dependency is present now, so whatever can never be placed is in a cycle or behind one.
        List<ModPack> satisfied = new(remaining.Count);
        HashSet<string> placed = new(StringComparer.Ordinal);
        for (bool added = true; added;)
        {
            added = false;
            for (int i = remaining.Count - 1; i >= 0; i--)
            {
                ModManifest manifest = remaining[i].Manifest;
                if (Array.TrueForAll(manifest.Dependencies, placed.Contains))
                {
                    _ = placed.Add(manifest.Id);
                    satisfied.Add(remaining[i]);
                    remaining.RemoveAt(i);
                    added = true;
                }
            }
        }

        for (int i = 0; i < remaining.Count; i++)
        {
            ModManifest manifest = remaining[i].Manifest;
            string dependency = Array.Find(manifest.Dependencies, dep => !placed.Contains(dep)) ?? manifest.Id;
            leftOut.Add(new ModLeftOut(manifest.Id, ModLeftOutReason.DependencyCycle, dependency));
        }

        return satisfied;
    }

    // What a bad file on disk throws; anything else is a bug and is not hidden.
    private static bool IsPackFailure(Exception ex) =>
        ex is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    // With `leftOut` null the first bad pack throws; otherwise it is recorded there and the scan goes on.
    private static List<ModPack> ScanAllPacks(string fullModsDir, string cacheRoot, ICollection<ModLeftOut>? leftOut = null)
    {
        List<ModPack> packs = [];
        HashSet<string> seenIds = new(StringComparer.Ordinal);
        HashSet<string> duplicates = new(StringComparer.Ordinal);

        string[] subDirs;
        List<string> archives = [];
        try
        {
            subDirs = Directory.GetDirectories(fullModsDir);
            archives.AddRange(Directory.GetFiles(fullModsDir, "*.zip", SearchOption.TopDirectoryOnly));
            archives.AddRange(Directory.GetFiles(fullModsDir, "*.cpack", SearchOption.TopDirectoryOnly));
        }
        catch (Exception ex) when (leftOut is not null && IsPackFailure(ex))
        {
            leftOut.Add(new ModLeftOut(Path.GetFileName(fullModsDir), ModLeftOutReason.Broken));
            return packs;
        }

        Array.Sort(subDirs, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < subDirs.Length; i++)
        {
            string dir = subDirs[i];
            if (Path.GetFileName(dir).StartsWith('.') || !File.Exists(Path.Combine(dir, ManifestFileName)))
            {
                continue;
            }

            try
            {
                AddScannedPack(dir, isArchive: false, archivePath: null, seenIds, duplicates, packs, leftOut);
            }
            catch (Exception ex) when (leftOut is not null && IsPackFailure(ex))
            {
                leftOut.Add(new ModLeftOut(Path.GetFileName(dir), ModLeftOutReason.Broken));
            }
        }

        archives.Sort(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < archives.Count; i++)
        {
            string archivePath = archives[i];
            try
            {
                string extractedRoot = ModArchiveExtractor.Extract(archivePath, cacheRoot);
                if (!File.Exists(Path.Combine(extractedRoot, ManifestFileName)))
                {
                    if (leftOut is null)
                    {
                        throw new InvalidDataException($"Mod archive '{Path.GetFileName(archivePath)}' does not contain a root {ManifestFileName}.");
                    }

                    leftOut.Add(new ModLeftOut(Path.GetFileName(archivePath), ModLeftOutReason.NoManifest));
                    continue;
                }

                AddScannedPack(extractedRoot, isArchive: true, archivePath, seenIds, duplicates, packs, leftOut);
            }
            catch (Exception ex) when (leftOut is not null && IsPackFailure(ex))
            {
                leftOut.Add(new ModLeftOut(Path.GetFileName(archivePath), ModLeftOutReason.Broken));
            }
        }

        // Neither of two packs with one id can be told to be the right one.
        _ = packs.RemoveAll(pack => duplicates.Contains(pack.Manifest.Id));
        return packs;
    }

    private static void AddScannedPack(
        string rootDir,
        bool isArchive,
        string? archivePath,
        HashSet<string> seenIds,
        HashSet<string> duplicates,
        List<ModPack> destination,
        ICollection<ModLeftOut>? leftOut)
    {
        string manifestPath = Path.Combine(rootDir, ManifestFileName);
        ModManifest manifest = ModManifest.LoadFromJson(File.ReadAllText(manifestPath), manifestPath);
        if (!seenIds.Add(manifest.Id))
        {
            if (leftOut is null)
            {
                throw new InvalidDataException($"Duplicate mod id '{manifest.Id}' discovered in '{rootDir}'.");
            }

            _ = duplicates.Add(manifest.Id);
            leftOut.Add(new ModLeftOut(Path.GetFileName(archivePath ?? rootDir), ModLeftOutReason.DuplicateId, manifest.Id));
            return;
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
