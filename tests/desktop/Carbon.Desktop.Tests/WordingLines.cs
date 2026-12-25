// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Testing;

namespace Carbon.Desktop.Tests;

/// <summary>Every line of the shipped locale files, as written and as a language says it.</summary>
internal static class WordingLines
{
    /// <summary>Gets every line of a language file as it is written, by key, placeholders untouched.</summary>
    public static IReadOnlyDictionary<string, string> Written(string language)
    {
        Dictionary<string, string> lines = new(StringComparer.Ordinal);
        string section = string.Empty;
        foreach (string line in File.ReadLines(Path.Combine(RepositoryPaths.Root, "resources", "localization", language + ".ini")))
        {
            if (line.StartsWith('['))
            {
                section = line.Trim('[', ']', ' ');
            }
            else if (line.IndexOf('=', StringComparison.Ordinal) is > 0 and int equals && !line.StartsWith(';') && !line.StartsWith('#'))
            {
                lines[$"{section}.{line[..equals].Trim()}"] = line[(equals + 1)..].Trim();
            }
        }

        return lines;
    }

    /// <summary>Gets a localizer of its own, so a test never changes the language of the shared one.</summary>
    public static Localizer In(string language)
    {
        Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory()!));
        _ = localizer.SetLanguage(language);
        return localizer;
    }
}
