// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Configuration.Merging;
using Carbon.Configuration.Modding;
using Carbon.Contracts.Config.Documents;

using Carbon.Runtime.Configuration.Reload;
using Carbon.Runtime.Modding;

namespace Carbon.Runtime.Configuration.Snapshots;
/// <summary>
/// Loads base <c>*.json</c> documents, merges Tier 1 <see cref="IModSource"/> overlays via
/// <see cref="ConfigJsonMerger"/>, hashes canonical payloads, and computes snapshot diffs (ADR-014, ADR-069).
/// </summary>
internal static class ConfigSnapshotBuilder
{
    public static ConfigSnapshot Build(
        string directory,
        IModSource? modSource,
        FrozenSet<string> operatorOnly,
        ConfigSnapshot? previous,
        Action<IDictionary<string, byte[]>>? rewrite = null)
    {
        if (directory.Length == 0 || !Directory.Exists(directory))
        {
            throw new InvalidDataException($"Config directory '{directory}' does not exist.");
        }

        Dictionary<string, byte[]> mergedByDoc = LoadBaseDocuments(directory);
        IReadOnlyList<ModPack> mods = modSource?.Discover() ?? [];
        List<string> ignored = ApplyModOverlays(mods, operatorOnly, mergedByDoc);
        if (rewrite is not null)
        {
            Rewrite(mergedByDoc, rewrite);
        }

        if (mergedByDoc.Count > ConfigProtocolLimits.MaxDocuments)
        {
            throw new InvalidDataException($"{mergedByDoc.Count} config documents exceed the limit of {ConfigProtocolLimits.MaxDocuments}.");
        }

        List<string> orderedNames = [.. mergedByDoc.Keys];
        orderedNames.Sort(StringComparer.Ordinal);

        List<ConfigManifestEntry> entries = new(orderedNames.Count);
        List<ConfigCatalogEntry> documents = new(orderedNames.Count);
        for (int i = 0; i < orderedNames.Count; i++)
        {
            string name = orderedNames[i];
            byte[] canonical = mergedByDoc[name];
            if (canonical.Length > ConfigProtocolLimits.MaxDocumentBytes)
            {
                throw RefusedConfigFile.Because($"{name}.json", $"Config document '{name}.json' exceeds {ConfigProtocolLimits.MaxDocumentBytes} bytes.");
            }

            ulong hash = ConfigContentHash.Compute(canonical);
            uint version = 1;
            if (previous is not null && previous.Catalog.TryGet(name, out ConfigCatalogEntry? old))
            {
                version = old.ContentHash == hash ? old.Version : old.Version + 1;
            }

            entries.Add(new ConfigManifestEntry(name, hash, canonical.Length, version));
            documents.Add(new ConfigCatalogEntry(name, hash, version, canonical));
        }

        ModAssetSnapshot nextAssets = ModAssetSnapshotBuilder.Build(mods, previous?.Assets);
        bool modsChanged = previous is not null && HaveModsChanged(previous, mods, nextAssets);
        bool assetsChanged = previous is not null && nextAssets.ManifestVersion != previous.Assets.ManifestVersion;
        uint manifestVersion = 1;
        if (previous is not null)
        {
            ConfigSnapshot candidate = new([.. entries], new ConfigCatalog(previous.Catalog.ManifestVersion, documents), mods, nextAssets, modsChanged, assetsChanged);
            ConfigManifestChange docDiff = DiffDocuments(previous, candidate);
            manifestVersion = docDiff.HasChanges
                ? previous.Catalog.ManifestVersion + 1
                : previous.Catalog.ManifestVersion;
        }

        return new ConfigSnapshot([.. entries], new ConfigCatalog(manifestVersion, documents), mods, nextAssets, modsChanged, assetsChanged)
        {
            IgnoredOverlays = ignored,
        };
    }

    public static ConfigManifestChange DiffDocuments(ConfigSnapshot previous, ConfigSnapshot next)
    {
        List<string> changed = [];
        foreach (ConfigManifestEntry entry in next.Entries)
        {
            if (!previous.Catalog.TryGet(entry.Name, out ConfigCatalogEntry? old) || old.ContentHash != entry.ContentHash)
            {
                changed.Add(entry.Name);
            }
        }

        List<string> removed = [];
        foreach (ConfigManifestEntry entry in previous.Entries)
        {
            if (!next.Catalog.Contains(entry.Name))
            {
                removed.Add(entry.Name);
            }
        }

        return new ConfigManifestChange(next.Catalog.ManifestVersion, changed, removed);
    }

    // A document the rewrite changed is made canonical again, so that its hash names what is sent.
    private static void Rewrite(Dictionary<string, byte[]> documents, Action<IDictionary<string, byte[]>> rewrite)
    {
        Dictionary<string, byte[]> before = new(documents, StringComparer.Ordinal);
        rewrite(documents);
        foreach (string name in before.Keys)
        {
            byte[] after = documents[name];
            if (!ReferenceEquals(before[name], after))
            {
                documents[name] = ConfigJsonCanonicalizer.Canonicalize(after);
            }
        }
    }

    private static Dictionary<string, byte[]> LoadBaseDocuments(string directory)
    {
        string[] files = Directory.GetFiles(directory, GameConfigStore.SearchPattern, SearchOption.TopDirectoryOnly);
        Array.Sort(files, StringComparer.Ordinal);
        Dictionary<string, byte[]> docs = new(StringComparer.Ordinal);

        foreach (string file in files)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (!ConfigDocumentName.IsValid(name))
            {
                throw RefusedConfigFile.Because(Path.GetFileName(file), $"Config file '{Path.GetFileName(file)}' must be named [a-z0-9_-] (max {ConfigProtocolLimits.MaxNameLength} chars).");
            }

            try
            {
                docs[name] = ConfigJsonCanonicalizer.Canonicalize(File.ReadAllBytes(file));
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                throw RefusedConfigFile.Because(Path.GetFileName(file), $"Config file '{Path.GetFileName(file)}': {ex.Message}", ex);
            }
        }

        return docs;
    }

    private static List<string> ApplyModOverlays(
        IReadOnlyList<ModPack> mods, FrozenSet<string> operatorOnly, Dictionary<string, byte[]> mergedByDoc)
    {
        List<string> ignored = [];
        for (int m = 0; m < mods.Count; m++)
        {
            ModPack mod = mods[m];
            string modConfigDir = Path.Combine(mod.RootDirectory, "config");
            if (!Directory.Exists(modConfigDir))
            {
                continue;
            }

            string[] modFiles = Directory.GetFiles(modConfigDir, GameConfigStore.SearchPattern, SearchOption.TopDirectoryOnly);
            Array.Sort(modFiles, StringComparer.Ordinal);
            for (int f = 0; f < modFiles.Length; f++)
            {
                string modFile = modFiles[f];
                string docName = Path.GetFileNameWithoutExtension(modFile);
                if (!ConfigDocumentName.IsValid(docName))
                {
                    throw RefusedConfigFile.Because(
                        OverlayName(mod, modFile), $"Mod '{mod.Manifest.Id}' config file '{Path.GetFileName(modFile)}' must be named [a-z0-9_-] (max {ConfigProtocolLimits.MaxNameLength} chars).");
                }

                if (operatorOnly.Contains(docName))
                {
                    ignored.Add(OverlayName(mod, modFile));
                    continue;
                }

                try
                {
                    byte[] overlayRaw = File.ReadAllBytes(modFile);
                    mergedByDoc[docName] = mergedByDoc.TryGetValue(docName, out byte[]? existingBytes)
                        ? ConfigJsonCanonicalizer.Canonicalize(ConfigJsonMerger.Merge(existingBytes, overlayRaw, docName))
                        : ConfigJsonCanonicalizer.Canonicalize(overlayRaw);
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    throw RefusedConfigFile.Because(
                        OverlayName(mod, modFile), $"Mod '{mod.Manifest.Id}' config overlay '{Path.GetFileName(modFile)}': {ex.Message}", ex);
                }
            }
        }

        return ignored;
    }

    private static string OverlayName(ModPack mod, string file) => $"{mod.Manifest.Id}/config/{Path.GetFileName(file)}";

    private static bool HaveModsChanged(
        ConfigSnapshot previousSnapshot,
        IReadOnlyList<ModPack> next,
        ModAssetSnapshot nextAssets)
    {
        if (nextAssets.ManifestVersion != previousSnapshot.Assets.ManifestVersion)
        {
            return true;
        }

        IReadOnlyList<ModPack> previous = previousSnapshot.Mods;
        if (previous.Count != next.Count)
        {
            return true;
        }

        for (int i = 0; i < previous.Count; i++)
        {
            ModPack a = previous[i];
            ModPack b = next[i];
            if (!string.Equals(a.Manifest.Id, b.Manifest.Id, StringComparison.Ordinal) ||
                !string.Equals(a.Manifest.Version, b.Manifest.Version, StringComparison.Ordinal) ||
                !string.Equals(a.RootDirectory, b.RootDirectory, StringComparison.Ordinal) ||
                a.ScriptFiles.Count != b.ScriptFiles.Count)
            {
                return true;
            }

            for (int s = 0; s < a.ScriptFiles.Count; s++)
            {
                if (!string.Equals(a.ScriptFiles[s], b.ScriptFiles[s], StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        // Script contents may be edited in-place without changing paths/mod metadata; run script reload whenever
        // script files exist so modified rules/commands are picked up on /reload.
        for (int i = 0; i < next.Count; i++)
        {
            if (next[i].ScriptFiles.Count > 0)
            {
                return true;
            }
        }

        return false;
    }
}
