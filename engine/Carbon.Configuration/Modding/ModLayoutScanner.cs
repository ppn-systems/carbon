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
    public static ModPack Scan(ModManifest manifest, string rootDir, bool isArchive, string? archivePath)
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

        string? artDir = OptionalSubdir(rootDir, "assets", "art");
        string? audioDir = OptionalSubdir(rootDir, "assets", "audio");
        string? vfxDir = OptionalSubdir(rootDir, "assets", "vfx");
        string? locDir = OptionalSubdir(rootDir, "assets", "localization");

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
            isArchive,
            archivePath,
            configFiles.Count == 0 ? FrozenDictionary<string, string>.Empty : configFiles.ToFrozenDictionary(StringComparer.Ordinal),
            artDir,
            audioDir,
            vfxDir,
            locDir,
            scriptFiles,
            packIconPath);
    }

    private static string? OptionalSubdir(string rootDir, string part1, string part2)
    {
        string path = Path.Combine(rootDir, part1, part2);
        return Directory.Exists(path) ? path : null;
    }
}
