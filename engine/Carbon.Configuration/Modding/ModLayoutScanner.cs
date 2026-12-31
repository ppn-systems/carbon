// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using Carbon.Contracts.Config.Documents;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Scans an unpacked mod directory layout (<c>config/*.json</c>, <c>assets/*</c>, <c>scripts/*.script.json</c>)
/// into an immutable <see cref="ModPack"/> (ADR-069).
/// </summary>
internal static class ModLayoutScanner
{
    public static ModPack Scan(ModManifest manifest, string rootDir, string? archivePath)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDir);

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

        ModAssetFolders assets = ModAssetFolders.Under(rootDir);

        string candidateIcon = Path.Combine(rootDir, ModPackFormat.PackIconFileName);
        string? packIconPath = File.Exists(candidateIcon) ? candidateIcon : null;

        string[] scriptFiles = [];
        string scriptsDir = Path.Combine(rootDir, "scripts");
        if (Directory.Exists(scriptsDir))
        {
            scriptFiles = Directory.GetFiles(scriptsDir, "*.script.json", SearchOption.TopDirectoryOnly);
            Array.Sort(scriptFiles, StringComparer.OrdinalIgnoreCase);
        }

        return new ModPack(
            manifest,
            rootDir,
            archivePath,
            configFiles.Count == 0 ? FrozenDictionary<string, string>.Empty : configFiles.ToFrozenDictionary(StringComparer.Ordinal),
            assets,
            scriptFiles,
            packIconPath);
    }
}
