// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Carbon.Configuration.Modding;

namespace Carbon.ModTool;

/// <summary>
/// Validates and packages a Carbon community mod folder into a sandbox-verified <c>.cpack</c> ZIP archive
/// (ADR-069, ADR-071).
/// </summary>
public static class ModPackBuilder
{
    /// <summary>
    /// Validates <paramref name="sourceDirectory"/>, packs eligible files into <paramref name="outputPath"/> (defaulting
    /// to <c>&lt;id&gt;-&lt;version&gt;.cpack</c> next to the source folder), and round-trip verifies extraction.
    /// </summary>
    public static string Pack(string sourceDirectory, string? outputPath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceDirectory);
        string fullSource = Path.GetFullPath(sourceDirectory);
        ModValidationReport report = ModPackValidator.ValidateDirectory(fullSource);
        if (!report.IsValid || report.Manifest is null)
        {
            string reason = report.Errors.Count > 0 ? string.Join(" | ", report.Errors) : "Invalid mod pack.";
            throw new InvalidDataException($"Cannot package '{fullSource}': {reason}");
        }

        string destPath = ResolveOutputPath(fullSource, report.Manifest, outputPath);
        string? destDir = Path.GetDirectoryName(destPath);
        if (!string.IsNullOrEmpty(destDir))
        {
            _ = Directory.CreateDirectory(destDir);
        }

        List<(string FullPath, string EntryName)> entries = [];
        foreach (string file in Directory.EnumerateFiles(fullSource, "*", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(fullSource, file).Replace('\\', '/');
            if (ModPackValidator.IsIgnoredHiddenPath(rel))
            {
                continue;
            }

            entries.Add((file, rel));
        }

        entries.Sort(static (a, b) => StringComparer.Ordinal.Compare(a.EntryName, b.EntryName));

        string tempOut = $"{destPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (FileStream fs = new(tempOut, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (ZipArchive zip = new(fs, ZipArchiveMode.Create, leaveOpen: false))
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    (string fullPath, string entryName) = entries[i];
                    ZipArchiveEntry zipEntry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
                    using FileStream input = File.OpenRead(fullPath);
                    using Stream output = zipEntry.Open();
                    input.CopyTo(output);
                }
            }

            VerifyExtractionRoundTrip(tempOut, report.Manifest.Id);
            File.Move(tempOut, destPath, overwrite: true);
            return destPath;
        }
        finally
        {
            if (File.Exists(tempOut))
            {
                try
                {
                    File.Delete(tempOut);
                }
                catch (IOException)
                {
                }
            }
        }
    }

    private static string ResolveOutputPath(string fullSource, ModManifest manifest, string? outputPath)
    {
        if (!string.IsNullOrWhiteSpace(outputPath))
        {
            return Path.GetFullPath(outputPath);
        }

        string parent = Directory.GetParent(fullSource)?.FullName ?? Environment.CurrentDirectory;
        return Path.Combine(parent, $"{manifest.Id}-{manifest.Version}.cpack");
    }

    private static void VerifyExtractionRoundTrip(string archivePath, string expectedModId)
    {
        string verifyCache = Path.Combine(Path.GetTempPath(), $"carbon_pack_verify_{Guid.NewGuid():N}");
        try
        {
            string extractedRoot = ModArchiveExtractor.Extract(archivePath, verifyCache);
            string manifestPath = Path.Combine(extractedRoot, ModPackFormat.ManifestFileName);
            ModManifest reloaded = ModManifest.LoadFromJson(File.ReadAllText(manifestPath), manifestPath);
            if (!string.Equals(reloaded.Id, expectedModId, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"Archive round-trip ID mismatch ('{reloaded.Id}' vs '{expectedModId}').");
            }
        }
        finally
        {
            if (Directory.Exists(verifyCache))
            {
                try
                {
                    Directory.Delete(verifyCache, recursive: true);
                }
                catch (IOException)
                {
                }
            }
        }
    }
}
