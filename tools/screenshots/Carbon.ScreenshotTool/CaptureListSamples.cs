// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Configuration;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Singleplayer;
using Carbon.Configuration.Ini;
using Carbon.Contracts.Common.Seasons;
using Carbon.App.Menu;
using Carbon.Economy.Rules;

namespace Carbon.ScreenshotTool;

/// <summary>Fills the lists a capture shows with more rows than fit: worlds, languages and mod packs.</summary>
internal static class CaptureListSamples
{
    private const int Rows = 9;

    /// <summary>Gets rules that differ from the standard in every way a row can show.</summary>
    public static WorldRules Harsh { get; } = new()
    {
        Difficulty = Difficulty.Harsh,
        PowerRate = 2,
        GrowthRate = 4,
        Festival = SeasonKind.Halloween,
    };

    // The first sample worlds, by name, show what a row says of its rules; the rest run on the standard ones.
    private static readonly WorldRules[] s_rules =
    [
        Harsh,
        new() { Difficulty = Difficulty.Relaxed },
        new() { TrainingRate = 5, Festival = SeasonKind.None },
    ];

    /// <summary>Creates sample worlds when the scenario's own folder has none.</summary>
    public static void Worlds(MenuFlow flow)
    {
        if (flow.Worlds.Store.List().Count > 0)
        {
            return;
        }

        for (int i = 1; i <= Rows; i++)
        {
            _ = flow.Worlds.Store.Create(
                $"Sample World {i.ToString(CultureInfo.InvariantCulture)}", (ulong)(1000 + i), rules: i <= s_rules.Length ? s_rules[i - 1] : null);
        }
    }

    /// <summary>Adds made-up languages, each with the English texts, to the shipped ones.</summary>
    public static WorldRules OneLife { get; } = new() { Difficulty = Difficulty.OneLife };

    // Three worlds, the newest of them one whose life has ended, as the host would have marked it (ADR-202 D12).
    public static void EndedWorld(MenuFlow flow)
    {
        if (flow.Worlds.Store.List().Count > 0)
        {
            return;
        }

        _ = flow.Worlds.Store.Create("Sample World 2", 1002UL, rules: Harsh);
        _ = flow.Worlds.Store.Create("Sample World 3", 1003UL);
        LocalWorldEntry ended = flow.Worlds.Store.Create("A Last Life", 1001UL, rules: OneLife);
        File.WriteAllText(Path.Combine(ended.WorldDirectory, LocalWorldEnd.FileName), "day = 12\nrealm = forsaken_stray\n");
    }

    public static void Languages(ResourceRoots resources) => GameText.Current = SampleLanguages(resources, GameText.Current.Language);

    internal static Localizer SampleLanguages(string current) => SampleLanguages(ResourcePathLocator.Machine(), current);

    /// <summary>Builds the shipped languages and the made-up ones after them, speaking <paramref name="current"/>.</summary>
    internal static Localizer SampleLanguages(ResourceRoots resources, string current)
    {
        string directory = LocaleCatalog.TryFindDirectory(resources) ?? throw new InvalidOperationException("resources/localization not found");
        IniDocument manifest = IniDocument.Load(Path.Combine(directory, LocaleCatalog.ManifestFileName));
        LocaleCatalog shipped = LocaleCatalog.Load(directory);
        Dictionary<string, IReadOnlyDictionary<string, string>> tables = new(StringComparer.Ordinal);
        string text = File.ReadAllText(Path.Combine(directory, LocaleCatalog.ManifestFileName));
        foreach (LocaleInfo locale in LocaleManifest.FromIni(manifest).Locales)
        {
            tables[locale.Code] = shipped.GetTable(locale.Code);
        }

        for (int i = 1; i <= Rows; i++)
        {
            string code = $"x{i.ToString(CultureInfo.InvariantCulture)}";
            text += $"""

                [locale.{code}]
                name = Sample Language {i.ToString(CultureInfo.InvariantCulture)}
                group = ,
                decimal = .
                date = yyyy-MM-dd
                fonts = inter_medium.ttf@16

                """;
            tables[code] = shipped.GetTable(LocaleCatalog.FallbackLocale);
        }

        Localizer localizer = new(LocaleCatalog.FromTables(LocaleManifest.FromIni(IniDocument.Parse(text)), tables));
        _ = localizer.SetLanguage(current);
        return localizer;
    }

    /// <summary>Writes sample packs into <paramref name="directory"/>: as many enabled as disabled.</summary>
    public static void Packs(string directory)
    {
        for (int i = 1; i <= Rows * 2; i++)
        {
            string number = i.ToString("00", CultureInfo.InvariantCulture);
            string root = Path.Combine(directory, $"sample_{number}");
            _ = Directory.CreateDirectory(Path.Combine(root, "assets"));
            string enabled = i <= Rows ? "true" : "false";
            File.WriteAllText(
                Path.Combine(root, "mod.json"),
                $$"""{"id":"sample_{{number}}","name":"Sample Pack {{number}}","version":"1.0.0","description":"A pack made for this capture","enabled":{{enabled}}}""");
        }
    }
}
