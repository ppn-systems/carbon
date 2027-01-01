// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using Carbon.App.Abstractions.Localization;

namespace Carbon.Desktop.Tests;

/// <summary>Every line of the shipped locale files, as written and as a language says it.</summary>
internal static class WordingLines
{
    /// <summary>Gets every line of a language file as it is written, by key, placeholders untouched.</summary>
    public static IReadOnlyDictionary<string, string> Written(string language) =>
        LocaleCatalog.LoadTable(Path.Combine(LocaleCatalog.TryFindDirectory(TestMachine.Resources)!, language + ".ini"));

    /// <summary>Gets a localizer of its own, so a test never changes the language of the shared one.</summary>
    public static Localizer In(string language)
    {
        Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory(TestMachine.Resources)!));
        _ = localizer.SetLanguage(language);
        return localizer;
    }
}
