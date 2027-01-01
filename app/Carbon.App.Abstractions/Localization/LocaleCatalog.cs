// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.App.Abstractions.Configuration;
using Carbon.Configuration.Ini;

namespace Carbon.App.Abstractions.Localization;

/// <summary>
/// Loads <c>resources/localization</c>: the <c>locales.ini</c> manifest and each locale's <c>&lt;code&gt;.ini</c> key → string table (ADR-023 D1).
/// </summary>
public sealed class LocaleCatalog
{
    /// <summary>The fallback locale code; its table is the source of truth.</summary>
    public const string FallbackLocale = "en";

    /// <summary>File name of the locale manifest.</summary>
    public const string ManifestFileName = "locales.ini";

    /// <summary>Extension of locale table files.</summary>
    public const string TableExtension = ".ini";

    private readonly Dictionary<string, IReadOnlyDictionary<string, string>> _tables;

    private LocaleCatalog(LocaleManifest manifest, Dictionary<string, IReadOnlyDictionary<string, string>> tables)
    {
        this.Manifest = manifest;
        _tables = tables;
    }

    /// <summary>Gets the parsed locale manifest.</summary>
    public LocaleManifest Manifest { get; }

    /// <summary>
    /// Creates a catalog from in-memory tables (tests and tools).
    /// </summary>
    /// <param name="manifest">The locale manifest.</param>
    /// <param name="tables">Locale code → key → text.</param>
    /// <returns>The catalog.</returns>
    public static LocaleCatalog FromTables(LocaleManifest manifest, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> tables)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(tables);
        Dictionary<string, IReadOnlyDictionary<string, string>> copy = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, IReadOnlyDictionary<string, string>> pair in tables)
        {
            copy[pair.Key] = pair.Value;
        }

        return new LocaleCatalog(manifest, copy);
    }

    /// <summary>
    /// Loads the manifest and every listed locale table from <paramref name="directory"/>.
    /// </summary>
    /// <param name="directory">The <c>resources/localization</c> directory.</param>
    /// <returns>The catalog.</returns>
    public static LocaleCatalog Load(string directory)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory, nameof(directory));
        LocaleManifest manifest = LocaleManifest.FromIni(IniDocument.Load(Path.Combine(directory, ManifestFileName)));

        Dictionary<string, IReadOnlyDictionary<string, string>> tables = new(StringComparer.Ordinal);
        foreach (LocaleInfo locale in manifest.Locales)
        {
            tables[locale.Code] = LoadTable(Path.Combine(directory, locale.Code + TableExtension));
        }

        return new LocaleCatalog(manifest, tables);
    }

    /// <summary>Parses one locale file (<c>[section]</c> + <c>key</c> → <c>section.key</c>).</summary>
    /// <param name="path">Path of <c>&lt;code&gt;.ini</c>.</param>
    /// <returns>Key → text.</returns>
    /// <exception cref="IniFormatException">The file is malformed or has duplicate keys.</exception>
    public static Dictionary<string, string> LoadTable(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path, nameof(path));
        return IniDocument.Load(path).ToDictionary();
    }

    /// <summary>
    /// Searches the runtime base directory, the working directory and their parents for <c>resources/localization</c>.
    /// </summary>
    /// <returns>The directory path, or <see langword="null"/> when not found.</returns>
    public static string? TryFindDirectory() => TryFindDirectory(ResourcePathLocator.Machine());

    /// <summary>Searches <paramref name="resources"/> for <c>resources/localization</c>.</summary>
    /// <returns>The directory path, or <see langword="null"/> when not found.</returns>
    public static string? TryFindDirectory(ResourceRoots resources)
    {
        ArgumentNullException.ThrowIfNull(resources);
        return resources.TryFindDirectory(ManifestFileName, "localization");
    }

    /// <summary>Returns the table of <paramref name="code"/>, or an empty table when the locale is unknown.</summary>
    /// <param name="code">Locale code.</param>
    /// <returns>Key → text.</returns>
    public IReadOnlyDictionary<string, string> GetTable(string code) =>
        _tables.TryGetValue(code, out IReadOnlyDictionary<string, string>? table) ? table : s_empty;

    /// <summary>
    /// Merges any <c>&lt;lang&gt;.ini</c> files present in <paramref name="directory"/> on top of matching locales
    /// (last-applied overlay wins per key; existing unoverridden keys remain intact, ADR-069).
    /// </summary>
    /// <returns>Number of localized entries added or overridden.</returns>
    public int ApplyOverlayDirectory(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return 0;
        }

        int applied = 0;
        foreach (LocaleInfo locale in this.Manifest.Locales)
        {
            string overlayPath = Path.Combine(directory, locale.Code + TableExtension);
            if (!File.Exists(overlayPath))
            {
                continue;
            }

            Dictionary<string, string> overlay = LoadTable(overlayPath);
            if (overlay.Count == 0)
            {
                continue;
            }

            Dictionary<string, string> merged = _tables.TryGetValue(locale.Code, out IReadOnlyDictionary<string, string>? existing)
                ? new Dictionary<string, string>(existing, StringComparer.Ordinal)
                : new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> kv in overlay)
            {
                merged[kv.Key] = kv.Value;
                applied++;
            }

            _tables[locale.Code] = merged;
        }

        return applied;
    }

    /// <summary>
    /// Loads the base localization catalog from <paramref name="directory"/> and merges <paramref name="overlayDirectories"/>
    /// in load order before returning (ADR-069).
    /// </summary>
    public static LocaleCatalog Load(string directory, IReadOnlyList<string>? overlayDirectories)
    {
        LocaleCatalog catalog = Load(directory);
        if (overlayDirectories is not null)
        {
            for (int i = 0; i < overlayDirectories.Count; i++)
            {
                _ = catalog.ApplyOverlayDirectory(overlayDirectories[i]);
            }
        }

        return catalog;
    }

    private static readonly IReadOnlyDictionary<string, string> s_empty = new Dictionary<string, string>(StringComparer.Ordinal);
}
