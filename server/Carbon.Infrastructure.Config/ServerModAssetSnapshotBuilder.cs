// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using Carbon.Configuration;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Assets;
using Carbon.Contracts.Config.Documents;
using Carbon.Contracts.Config.ModAssets;

namespace Carbon.Infrastructure.Config;

/// <summary>
/// Scans, validates, size-bounds, and hashes active community mod <c>assets/*</c> files into a
/// <see cref="ServerModAssetSnapshot"/> (ADR-071).
/// </summary>
internal static class ServerModAssetSnapshotBuilder
{
    public static ServerModAssetSnapshot Build(IReadOnlyList<ModPack> mods, ServerModAssetSnapshot? previous)
    {
        ArgumentNullException.ThrowIfNull(mods);

        if (mods.Count > ConfigProtocolLimits.MaxServerMods)
        {
            throw new InvalidDataException($"{mods.Count} active server mods exceed limit {ConfigProtocolLimits.MaxServerMods}.");
        }

        ServerModSummary[] summaries = new ServerModSummary[mods.Count];
        List<ServerModAssetEntry> entries = [];
        long totalBytes = 0;

        for (int i = 0; i < mods.Count; i++)
        {
            ModPack mod = mods[i];
            summaries[i] = new ServerModSummary(mod.Manifest.Id, mod.Manifest.Name, mod.Manifest.Version);

            ScanCategory(mod.Manifest.Id, ModAssetPath.CategoryArt, mod.ArtDirectory, entries, ref totalBytes);
            ScanCategory(mod.Manifest.Id, ModAssetPath.CategoryAudio, mod.AudioDirectory, entries, ref totalBytes);
            ScanCategory(mod.Manifest.Id, ModAssetPath.CategoryVfx, mod.VfxDirectory, entries, ref totalBytes);
            ScanCategory(mod.Manifest.Id, ModAssetPath.CategoryLocalization, mod.LocalizationDirectory, entries, ref totalBytes);
        }

        entries.Sort(static (a, b) => string.Compare(a.WirePath, b.WirePath, StringComparison.Ordinal));
        ServerModAssetEntry[] entryArray = [.. entries];
        FrozenDictionary<string, ServerModAssetEntry> byPath = entryArray.Length == 0
            ? FrozenDictionary<string, ServerModAssetEntry>.Empty
            : entryArray.ToFrozenDictionary(static e => e.WirePath, StringComparer.Ordinal);

        uint version = 1;
        if (previous is not null)
        {
            bool changed = HasChanged(previous, summaries, entryArray);
            version = changed ? previous.ManifestVersion + 1 : previous.ManifestVersion;
        }

        return new ServerModAssetSnapshot(version, summaries, entryArray, byPath);
    }

    public static bool HasChanged(
        ServerModAssetSnapshot previous,
        ServerModSummary[] nextMods,
        ServerModAssetEntry[] nextEntries)
    {
        if (previous.ServerMods.Length != nextMods.Length || previous.Entries.Length != nextEntries.Length)
        {
            return true;
        }

        for (int i = 0; i < nextMods.Length; i++)
        {
            if (previous.ServerMods[i] != nextMods[i])
            {
                return true;
            }
        }

        for (int i = 0; i < nextEntries.Length; i++)
        {
            ServerModAssetEntry a = previous.Entries[i];
            ServerModAssetEntry b = nextEntries[i];
            if (!string.Equals(a.WirePath, b.WirePath, StringComparison.Ordinal) ||
                a.ContentHash != b.ContentHash ||
                a.ByteLength != b.ByteLength)
            {
                return true;
            }
        }

        return false;
    }

    private static void ScanCategory(
        string modId,
        string category,
        string? categoryDirectory,
        List<ServerModAssetEntry> destination,
        ref long totalBytes)
    {
        if (string.IsNullOrWhiteSpace(categoryDirectory) || !Directory.Exists(categoryDirectory))
        {
            return;
        }

        string[] files = Directory.GetFiles(categoryDirectory, "*", SearchOption.AllDirectories);
        Array.Sort(files, StringComparer.Ordinal);
        for (int i = 0; i < files.Length; i++)
        {
            string filePath = files[i];
            string relative = Path.GetRelativePath(categoryDirectory, filePath).Replace('\\', '/');
            string wirePath = $"{modId}/{category}/{relative}";
            if (!ModAssetPath.IsValid(wirePath))
            {
                throw new InvalidDataException($"Mod '{modId}' contains disallowed or invalid asset path '{wirePath}'.");
            }

            if (destination.Count >= ConfigProtocolLimits.MaxModAssets)
            {
                throw new InvalidDataException($"Synced mod asset file count exceeds limit {ConfigProtocolLimits.MaxModAssets}.");
            }

            byte[] bytes = File.ReadAllBytes(filePath);
            if (bytes.Length > ConfigProtocolLimits.MaxAssetFileBytes)
            {
                throw new InvalidDataException($"Mod asset '{wirePath}' ({bytes.Length} bytes) exceeds limit {ConfigProtocolLimits.MaxAssetFileBytes}.");
            }

            totalBytes += bytes.Length;
            if (totalBytes > ConfigProtocolLimits.MaxTotalAssetBytes)
            {
                throw new InvalidDataException($"Total synced mod asset size exceeds limit {ConfigProtocolLimits.MaxTotalAssetBytes} bytes.");
            }

            ulong hash = ConfigContentHash.Compute(bytes);
            destination.Add(new ServerModAssetEntry(wirePath, modId, category, hash, bytes.Length, bytes));
        }
    }
}
