// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Carbon.Configuration.Ini;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What an item card and its summary say is in whole words, as the stat rows of the card are.</summary>
public sealed partial class ItemWordingTests
{
    // The sections a card and its summary take their lines from; of [item] the hints.
    private static readonly string[] s_cardSections = ["tooltip", "item_set", "gem", "enchanting"];

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void No_line_of_an_item_has_an_abbreviation(string language)
    {
        IniDocument words = IniDocument.Parse(File.ReadAllText(Path.Combine(RepositoryPaths.Root, "resources", "localization", language + ".ini")));
        List<string> lines = [];
        foreach (IniEntry entry in words.InSection("item"))
        {
            if (entry.Key.EndsWith(".hint", System.StringComparison.Ordinal))
            {
                lines.Add($"item.{entry.Key} = {entry.Value}");
            }
        }

        foreach (string section in s_cardSections)
        {
            foreach (IniEntry entry in words.InSection(section))
            {
                lines.Add($"{section}.{entry.Key} = {entry.Value}");
            }
        }

        lines.Should().HaveCountGreaterThan(200);
        lines.Should().NotContain(line => Abbreviation().IsMatch(line));
    }

    [GeneratedRegex(@"\b(DEF|HP|MP|ST|STA|ATK)\b")]
    private static partial Regex Abbreviation();
}
