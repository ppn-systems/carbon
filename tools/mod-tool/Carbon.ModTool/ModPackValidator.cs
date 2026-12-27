// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using Carbon.Configuration.Modding;
using Carbon.Contracts.Config.Documents;
using Nalix.Codec.Security.Primitives;

namespace Carbon.ModTool;

/// <summary>
/// Validates Carbon community mod directories and <c>.zip</c>/<c>.cpack</c> archives against engine schema,
/// extension allowlists, PNG signatures, and archive sandboxing limits (ADR-069, ADR-071).
/// </summary>
public static class ModPackValidator
{
    private static readonly byte[] s_pngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Validates either an unpacked mod directory or a <c>.zip</c>/<c>.cpack</c> archive file.</summary>
    public static ModValidationReport ValidatePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string full = Path.GetFullPath(path);
        if (Directory.Exists(full))
        {
            return ValidateDirectory(full);
        }

        if (File.Exists(full))
        {
            return ValidateArchive(full);
        }

        return new ModValidationReport([$"Mod path '{full}' does not exist."], [], 0, 0, null);
    }

    /// <summary>Validates an unpacked mod pack root directory containing <c>mod.json</c>.</summary>
    public static ModValidationReport ValidateDirectory(string directoryPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);
        string fullRoot = Path.GetFullPath(directoryPath);
        List<string> errors = [];
        List<string> warnings = [];

        if (!Directory.Exists(fullRoot))
        {
            return new ModValidationReport([$"Mod directory '{fullRoot}' does not exist."], warnings, 0, 0, null);
        }

        string manifestPath = Path.Combine(fullRoot, ModPackFormat.ManifestFileName);
        ModManifest? manifest = TryLoadManifest(manifestPath, errors, warnings);

        int fileCount = 0;
        long totalBytes = 0;
        foreach (string file in Directory.EnumerateFiles(fullRoot, "*", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(fullRoot, file).Replace('\\', '/');
            if (IsIgnoredHiddenPath(rel))
            {
                continue;
            }

            fileCount++;
            long len = new FileInfo(file).Length;
            totalBytes += len;
            ValidateRelativeEntry(rel, len, () => File.OpenRead(file), errors, warnings);
        }

        CheckSizeAndEntryCaps(fileCount, totalBytes, errors);
        return new ModValidationReport(errors, warnings, fileCount, totalBytes, manifest);
    }

    /// <summary>Validates a <c>.zip</c> or <c>.cpack</c> mod archive file without permanently unpacking it.</summary>
    public static ModValidationReport ValidateArchive(string archivePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(archivePath);
        string fullArchive = Path.GetFullPath(archivePath);
        List<string> errors = [];
        List<string> warnings = [];

        if (!File.Exists(fullArchive))
        {
            return new ModValidationReport([$"Archive '{fullArchive}' does not exist."], warnings, 0, 0, null);
        }

        FileInfo archiveInfo = new(fullArchive);
        if (archiveInfo.Length > ModPackFormat.MaxArchiveUncompressedBytes)
        {
            errors.Add($"Archive size ({archiveInfo.Length} bytes) exceeds 32 MiB limit.");
        }

        ModManifest? manifest = null;
        int fileCount = 0;
        long totalBytes = 0;

        try
        {
            using FileStream stream = File.OpenRead(fullArchive);
            using ZipArchive zip = new(stream, ZipArchiveMode.Read, leaveOpen: false);
            bool sawManifest = false;

            for (int i = 0; i < zip.Entries.Count; i++)
            {
                ZipArchiveEntry entry = zip.Entries[i];
                if (string.IsNullOrEmpty(entry.Name))
                {
                    continue;
                }

                string rel = entry.FullName.Replace('\\', '/');
                if (rel.StartsWith('/') || rel.Contains("..", StringComparison.Ordinal))
                {
                    errors.Add($"Unsafe archive entry path '{entry.FullName}'.");
                    continue;
                }

                fileCount++;
                totalBytes += entry.Length;

                if (string.Equals(rel, ModPackFormat.ManifestFileName, StringComparison.OrdinalIgnoreCase))
                {
                    sawManifest = true;
                    using Stream manifestStream = entry.Open();
                    using StreamReader reader = new(manifestStream);
                    manifest = ParseManifestJson(reader.ReadToEnd(), entry.FullName, errors, warnings);
                }

                ValidateRelativeEntry(rel, entry.Length, entry.Open, errors, warnings);
            }

            if (!sawManifest)
            {
                errors.Add($"Archive '{Path.GetFileName(fullArchive)}' is missing '{ModPackFormat.ManifestFileName}'.");
            }
        }
        catch (InvalidDataException ex)
        {
            errors.Add($"Corrupt ZIP archive: {ex.Message}");
        }

        CheckSizeAndEntryCaps(fileCount, totalBytes, errors);
        return new ModValidationReport(errors, warnings, fileCount, totalBytes, manifest);
    }

    internal static bool IsIgnoredHiddenPath(string relativeSlashPath)
    {
        string[] segments = relativeSlashPath.Split('/');
        for (int i = 0; i < segments.Length; i++)
        {
            if (segments[i].StartsWith('.'))
            {
                return true;
            }
        }

        return false;
    }

    private static ModManifest? TryLoadManifest(string manifestPath, List<string> errors, List<string> warnings)
    {
        if (!File.Exists(manifestPath))
        {
            errors.Add($"Missing required '{ModPackFormat.ManifestFileName}'.");
            return null;
        }

        return ParseManifestJson(File.ReadAllText(manifestPath), manifestPath, errors, warnings);
    }

    private static ModManifest? ParseManifestJson(string json, string sourceName, List<string> errors, List<string> warnings)
    {
        try
        {
            ModManifest manifest = ModManifest.LoadFromJson(json, sourceName);
            if (!ModManifest.IsSupportedApiVersion(manifest.CarbonApiVersion))
            {
                warnings.Add(
                    $"mod.json declares carbonApiVersion '{manifest.CarbonApiVersion}'; current supported API is '{ModManifest.CurrentCarbonApiVersion}'.");
            }

            return manifest;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidDataException)
        {
            errors.Add(ex.Message);
            return null;
        }
    }

    private static void ValidateRelativeEntry(
        string relPath,
        long length,
        Func<Stream> openStream,
        List<string> errors,
        List<string> warnings)
    {
        string ext = Path.GetExtension(relPath);
        if (!ModArchiveExtractor.IsAllowedExtension(ext))
        {
            errors.Add($"Disallowed file extension in '{relPath}' (allowed: .json, .ini, .ogg, .png, .txt, .md).");
            return;
        }

        if (string.Equals(relPath, ModPackFormat.PackIconFileName, StringComparison.OrdinalIgnoreCase))
        {
            ValidatePackIcon(relPath, length, openStream, errors);
            return;
        }

        if (relPath.StartsWith("config/", StringComparison.OrdinalIgnoreCase)
            && relPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
            && relPath.AsSpan(7).IndexOf('/') < 0)
        {
            string docName = Path.GetFileNameWithoutExtension(relPath);
            if (!ConfigDocumentName.IsValid(docName))
            {
                errors.Add($"Invalid config document name '{relPath}'.");
            }

            ValidateJsonFile(relPath, openStream, errors);
            return;
        }

        if (relPath.StartsWith("scripts/", StringComparison.OrdinalIgnoreCase)
            && relPath.EndsWith(".script.json", StringComparison.OrdinalIgnoreCase))
        {
            ValidateJsonFile(relPath, openStream, errors);
            return;
        }

        if (string.Equals(ext, ".json", StringComparison.OrdinalIgnoreCase))
        {
            ValidateJsonFile(relPath, openStream, errors);
        }
        else if (length == 0)
        {
            warnings.Add($"File '{relPath}' is empty (0 bytes).");
        }
    }

    private static void ValidatePackIcon(string relPath, long length, Func<Stream> openStream, List<string> errors)
    {
        if (length <= 0)
        {
            errors.Add($"'{relPath}' must not be empty.");
            return;
        }

        if (length > ModPackFormat.MaxPackIconBytes)
        {
            errors.Add($"'{relPath}' ({length} bytes) exceeds max {ModPackFormat.MaxPackIconBytes} bytes (256 KiB).");
            return;
        }

        Span<byte> header = stackalloc byte[8];
        if (length < header.Length)
        {
            errors.Add($"'{relPath}' must be a valid PNG file (64x64 RGBA PNG recommended).");
            return;
        }

        using Stream stream = openStream();
        stream.ReadExactly(header);
        if (!BitwiseOperations.FixedTimeEquals(header, s_pngSignature))
        {
            errors.Add($"'{relPath}' must be a valid PNG file (64x64 RGBA PNG recommended).");
        }
    }

    private static void ValidateJsonFile(string relPath, Func<Stream> openStream, List<string> errors)
    {
        try
        {
            using Stream stream = openStream();
            using JsonDocument doc = JsonDocument.Parse(stream);
            _ = doc.RootElement.ValueKind;
        }
        catch (JsonException ex)
        {
            errors.Add($"Malformed JSON in '{relPath}': {ex.Message}");
        }
    }

    private static void CheckSizeAndEntryCaps(int fileCount, long totalBytes, List<string> errors)
    {
        if (fileCount > ModPackFormat.MaxArchiveEntries)
        {
            errors.Add($"Pack contains {fileCount} files, exceeding max {ModPackFormat.MaxArchiveEntries} entries.");
        }

        if (totalBytes > ModPackFormat.MaxArchiveUncompressedBytes)
        {
            errors.Add($"Pack total uncompressed size ({totalBytes} bytes) exceeds 32 MiB cap.");
        }
    }
}
