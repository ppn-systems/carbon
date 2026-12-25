// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Carbon.Configuration.Ini;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Menu;

namespace Carbon.ScreenshotTool;

/// <summary>Fills the lists a capture shows with more rows than fit: worlds, languages and mod packs.</summary>
internal static class CaptureListSamples
{
    private const int Rows = 9;

    /// <summary>Creates sample worlds when the scenario's own folder has none.</summary>
    public static void Worlds(MenuFlow flow)
    {
        if (flow.Worlds.List().Count > 0)
        {
            return;
        }

        for (int i = 1; i <= Rows; i++)
        {
            _ = flow.Worlds.Create($"Sample World {i.ToString(CultureInfo.InvariantCulture)}", (ulong)(1000 + i));
        }
    }

    /// <summary>Adds made-up languages, each with the English texts, to the shipped ones.</summary>
    public static void Languages()
    {
        string directory = LocaleCatalog.TryFindDirectory() ?? throw new InvalidOperationException("resources/localization not found");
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
            text += $"\n[locale.{code}]\nname = Sample Language {i.ToString(CultureInfo.InvariantCulture)}\nfonts = inter_medium.ttf@16\n";
            tables[code] = shipped.GetTable(LocaleCatalog.FallbackLocale);
        }

        string current = GameText.Current.Language;
        Localizer localizer = new(LocaleCatalog.FromTables(LocaleManifest.FromIni(IniDocument.Parse(text)), tables));
        _ = localizer.SetLanguage(current);
        GameText.Current = localizer;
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
