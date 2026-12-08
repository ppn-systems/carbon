// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Reads and atomically persists <c>mods/mods.json</c> (<see cref="ModToggleDocument"/>) using Native-AOT JSON
/// metadata (ADR-069, ADR-071).
/// </summary>
public static class ModToggleStore
{
    /// <summary>Reads <c>mods.json</c> from <paramref name="modsDirectory"/>, returning defaults when absent.</summary>
    /// <exception cref="InvalidDataException">Thrown when an existing <c>mods.json</c> is malformed.</exception>
    public static ModToggleDocument Read(string modsDirectory)
    {
        if (string.IsNullOrWhiteSpace(modsDirectory))
        {
            return new ModToggleDocument();
        }

        string togglePath = Path.Combine(modsDirectory, ModDiscovery.ToggleFileName);
        if (!File.Exists(togglePath))
        {
            return new ModToggleDocument();
        }

        try
        {
            ModToggleDocument? doc = JsonSerializer.Deserialize(File.ReadAllText(togglePath), ModdingJsonContext.Default.ModToggleDocument);
            if (doc is null)
            {
                return new ModToggleDocument();
            }

            return Normalize(doc);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid {ModDiscovery.ToggleFileName}: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Builds a mod ID -> override load priority map from <see cref="ModToggleDocument.LoadOrder"/>.
    /// </summary>
    internal static IReadOnlyDictionary<string, int>? BuildPriorityOverrides(ModToggleDocument document)
    {
        if (document.LoadOrder.Count == 0)
        {
            return null;
        }

        Dictionary<string, int> map = new(document.LoadOrder.Count, StringComparer.Ordinal);
        for (int i = 0; i < document.LoadOrder.Count; i++)
        {
            string id = document.LoadOrder[i];
            if (!string.IsNullOrWhiteSpace(id))
            {
                _ = map.TryAdd(id, i);
            }
        }

        return map.Count == 0 ? null : map;
    }

    /// <summary>Atomically writes <paramref name="document"/> to <c>mods/mods.json</c>.</summary>
    public static void Save(string modsDirectory, ModToggleDocument document)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modsDirectory);
        ArgumentNullException.ThrowIfNull(document);

        string fullDir = Path.GetFullPath(modsDirectory);
        _ = Directory.CreateDirectory(fullDir);
        string togglePath = Path.Combine(fullDir, ModDiscovery.ToggleFileName);
        string tempPath = $"{togglePath}.{Guid.NewGuid():N}.tmp";
        byte[] utf8 = JsonSerializer.SerializeToUtf8Bytes(Normalize(document), ModdingJsonContext.Default.ModToggleDocument);

        bool moved = false;
        try
        {
            using (FileStream stream = new(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(utf8);
            }

            const int maxAttempts = 16;
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                try
                {
                    File.Move(tempPath, togglePath, overwrite: true);
                    moved = true;
                    break;
                }
                catch (Exception ex) when ((ex is UnauthorizedAccessException or IOException) && attempt < maxAttempts - 1)
                {
                    if (attempt < 4)
                    {
                        _ = Thread.Yield();
                    }
                    else
                    {
                        Thread.Sleep(Math.Min(attempt, 10));
                    }
                }
            }
        }
        finally
        {
            if (!moved && File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                }
            }
        }
    }

    private static ModToggleDocument Normalize(ModToggleDocument document) => new()
    {
        DisabledMods = NormalizeDistinct(document.DisabledMods),
        LoadOrder = NormalizeDistinct(document.LoadOrder),
    };

    private static List<string> NormalizeDistinct(List<string>? source)
    {
        if (source is null || source.Count == 0)
        {
            return [];
        }

        List<string> result = new(source.Count);
        HashSet<string> seen = new(StringComparer.Ordinal);
        for (int i = 0; i < source.Count; i++)
        {
            string? raw = source[i];
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            string trimmed = raw.Trim();
            if (seen.Add(trimmed))
            {
                result.Add(trimmed);
            }
        }

        return result;
    }
}
