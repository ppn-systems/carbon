// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Every <c>items.json</c> item has its icon file (same id and name) and an English and a Vietnamese name and hint, so a new item
/// cannot ship looking like another item, showing its raw code, or showing an English hint to Vietnamese players.
/// </summary>
public sealed class ItemCatalogConsistencyTests
{
    private static readonly string s_repoRoot = DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory);

    [Fact]
    public void Items_EveryItem_HasIconArtWithMatchingIdAndName()
    {
        List<string> problems = [];
        foreach (ItemArchetype item in ItemRules.LoadShippedDefaults().Items.All)
        {
            string path = Path.Combine(s_repoRoot, "resources", "art", "items", item.Code + ".cvg.json");
            if (!File.Exists(path))
            {
                problems.Add($"{item.Code}: no art file");
                continue;
            }

            using JsonDocument art = JsonDocument.Parse(File.ReadAllText(path));
            if (art.RootElement.GetProperty("itemId").GetUInt32() != item.Id)
            {
                problems.Add($"{item.Code}: art itemId {art.RootElement.GetProperty("itemId").GetUInt32()} != {item.Id}");
            }

            if (art.RootElement.GetProperty("displayName").GetString() != item.DisplayName)
            {
                problems.Add($"{item.Code}: art displayName '{art.RootElement.GetProperty("displayName").GetString()}' != '{item.DisplayName}'");
            }
        }

        problems.Should().BeEmpty("an item's icon file must carry the item's id and name");
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void Items_EveryItem_HasALocalizedNameAndHint(string locale)
    {
        // Without a hint key the tooltip falls back to the English actionHint from items.json (GameText.ItemHint).
        HashSet<string> keys = LocaleKeys(locale);
        string[] missing = [.. ItemRules.LoadShippedDefaults().Items.All.ToArray()
            .SelectMany(i => new[] { "item." + i.Code + ".name", "item." + i.Code + ".hint" })
            .Where(key => !keys.Contains(key))];

        missing.Should().BeEmpty($"every item needs item.<code>.name and item.<code>.hint in {locale}.ini");
    }

    private static HashSet<string> LocaleKeys(string locale)
    {
        // INI [section] + key = section.key (resources/localization/README.md).
        HashSet<string> keys = new(StringComparer.Ordinal);
        string section = string.Empty;
        foreach (string raw in File.ReadLines(Path.Combine(s_repoRoot, "resources", "localization", locale + ".ini")))
        {
            string line = raw.Trim();
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                section = line[1..^1];
                continue;
            }

            int equals = line.IndexOf('=', StringComparison.Ordinal);
            if (equals > 0 && !line.StartsWith(';'))
            {
                _ = keys.Add(section + "." + line[..equals].Trim());
            }
        }

        return keys;
    }
}
