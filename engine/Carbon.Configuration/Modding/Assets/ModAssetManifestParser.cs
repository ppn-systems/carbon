// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Config.Documents;
using Carbon.Contracts.Config.ModAssets;
using Carbon.Contracts.Config.ModAssets.S2C;

namespace Carbon.Configuration.Modding.Assets;

/// <summary>
/// Validates untrusted <see cref="ModAssetManifestChangedEvent"/> packets against protocol caps, mod ID formatting,
/// safe relative paths, and cumulative byte budgets (ADR-071).
/// </summary>
public static class ModAssetManifestParser
{
    /// <summary>Validates and parses <paramref name="manifest"/> into typed summaries and entries.</summary>
    public static bool TryParse(
        ModAssetManifestChangedEvent manifest,
        [NotNullWhen(true)] out ServerModSummary[]? mods,
        [NotNullWhen(true)] out ModAssetManifestEntry[]? entries,
        [NotNullWhen(false)] out string? error)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        mods = null;
        entries = null;

        string[] modIds = manifest.ModIds ?? [];
        string[] modNames = manifest.ModNames ?? [];
        string[] modVersions = manifest.ModVersions ?? [];
        int modCount = modIds.Length;
        if (modCount > ConfigProtocolLimits.MaxServerMods)
        {
            error = $"Asset manifest lists {modCount} server mods; limit is {ConfigProtocolLimits.MaxServerMods}.";
            return false;
        }

        if (modNames.Length != modCount || modVersions.Length != modCount)
        {
            error = "Asset manifest mod arrays have mismatched lengths.";
            return false;
        }

        HashSet<string> knownMods = new(modCount, StringComparer.Ordinal);
        ServerModSummary[] parsedMods = new ServerModSummary[modCount];
        for (int i = 0; i < modCount; i++)
        {
            string id = modIds[i];
            if (!ModId.IsValid(id) || !knownMods.Add(id))
            {
                error = $"Asset manifest mod entry {i} has invalid or duplicate id '{id}'.";
                return false;
            }

            string name = string.IsNullOrWhiteSpace(modNames[i]) ? id : modNames[i].Trim();
            string version = string.IsNullOrWhiteSpace(modVersions[i]) ? "1.0.0" : modVersions[i].Trim();
            parsedMods[i] = new ServerModSummary(id, name, version);
        }

        string[] paths = manifest.Paths ?? [];
        int assetCount = paths.Length;
        if (assetCount > ConfigProtocolLimits.MaxModAssets)
        {
            error = $"Asset manifest lists {assetCount} files; limit is {ConfigProtocolLimits.MaxModAssets}.";
            return false;
        }

        if (manifest.ContentHashes?.Length != assetCount || manifest.ByteLengths?.Length != assetCount)
        {
            error = "Asset manifest file arrays have mismatched lengths.";
            return false;
        }

        HashSet<string> seenPaths = new(assetCount, StringComparer.Ordinal);
        ModAssetManifestEntry[] parsedEntries = new ModAssetManifestEntry[assetCount];
        long totalBytes = 0;
        for (int i = 0; i < assetCount; i++)
        {
            string path = paths[i];
            if (!ModAssetPath.TryParse(path, out string modId, out _, out _) || !seenPaths.Add(path))
            {
                error = $"Asset manifest entry {i} has invalid or duplicate path '{path}'.";
                return false;
            }

            if (!knownMods.Contains(modId))
            {
                error = $"Asset manifest path '{path}' references unknown mod '{modId}'.";
                return false;
            }

            int byteLength = manifest.ByteLengths[i];
            if (byteLength is < 0 or > ConfigProtocolLimits.MaxAssetFileBytes)
            {
                error = $"Asset manifest path '{path}' has invalid byte length {byteLength}.";
                return false;
            }

            totalBytes += byteLength;
            if (totalBytes > ConfigProtocolLimits.MaxTotalAssetBytes)
            {
                error = $"Asset manifest cumulative byte size exceeds {ConfigProtocolLimits.MaxTotalAssetBytes} bytes.";
                return false;
            }

            parsedEntries[i] = new ModAssetManifestEntry(path, manifest.ContentHashes[i], byteLength);
        }

        mods = parsedMods;
        entries = parsedEntries;
        error = null;
        return true;
    }
}
