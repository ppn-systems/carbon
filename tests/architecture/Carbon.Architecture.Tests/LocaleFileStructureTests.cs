// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Ini;

namespace Carbon.Architecture.Tests;

/// <summary>
/// Structure guards for <c>resources/localization/*.ini</c> that run on the raw text, so a broken file is reported here
/// by name instead of surfacing as unrelated desktop test failures when the localizer cannot load (ADR-023 D7).
/// </summary>
public sealed class LocaleFileStructureTests
{
    [Fact]
    public void LocaleFiles_HaveNoDuplicateSections()
    {
        List<string> violations = [];
        foreach (string path in LocaleFiles())
        {
            Dictionary<string, int> firstLine = new(StringComparer.Ordinal);
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length < 2 || line[0] != '[' || line[^1] != ']')
                {
                    continue;
                }

                string section = line[1..^1].Trim();
                if (!firstLine.TryAdd(section, i + 1))
                {
                    violations.Add(
                        $"{RepositoryLayout.Relative(path)}: [{section}] is declared on line {firstLine[section]} and again on line {i + 1}. " +
                        $"Move the keys under line {i + 1} into the existing [{section}] section and delete the second header. " +
                        "Two branches that each add the same section merge cleanly in git but fail to load.");
                }
            }
        }

        Violations.ShouldBeEmpty(violations, "a locale file may declare each [section] only once (resources/localization/README.md)");
    }

    [Fact]
    public void LocaleFiles_ParseWithTheClientLoader()
    {
        List<string> violations = [];
        foreach (string path in LocaleFiles())
        {
            try
            {
                _ = IniDocument.Load(path);
            }
            catch (IniFormatException ex)
            {
                violations.Add($"{RepositoryLayout.Relative(path)}: {ex.Message}");
            }
        }

        Violations.ShouldBeEmpty(violations, "the desktop client loads these files at startup; a load error breaks every localized screen");
    }

    [Fact]
    public void LocaleValues_NameNoFixedKeyInBrackets()
    {
        List<string> violations = [];
        foreach (string path in LocaleFiles())
        {
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                if (NamesAFixedKey(lines[i]))
                {
                    violations.Add($"{RepositoryLayout.Relative(path)}:{i + 1}: {lines[i].Trim()}");
                }
            }
        }

        Violations.ShouldBeEmpty(violations, "keys can be rebound, so a hint names one with a placeholder such as [{key_craft}]");
    }

    [Theory]
    [InlineData("a = Craft it [C]", true)]
    [InlineData("a = {name} - [LMB] place", true)]
    [InlineData("a = {name} [U: FORGE]", true)]
    [InlineData("a = [Chuột trái] đặt", true)]
    [InlineData("a = [Shift+1] cast", true)]
    [InlineData("a = [F12]", true)]
    [InlineData("a = Craft it [{key_craft}]", false)]
    [InlineData("a = Forge [+] Upgradable", false)]
    [InlineData("a = [Server] {text}", false)]
    [InlineData("a = [x] Ready", false)]
    [InlineData("[craft]", false)]
    public void NamesAFixedKey_FindsABracketedKey(string line, bool found)
    {
        ArgumentNullException.ThrowIfNull(line);
        Assert.Equal(found, NamesAFixedKey(line));
    }

    // "[x]" is the ticked box of a filter, not the X key.
    private static bool NamesAFixedKey(string line) =>
        line.Contains('=', StringComparison.Ordinal) && !line.StartsWith(';') && s_bracketedKey.IsMatch(line);

    private static readonly Regex s_bracketedKey = new(
        @"\[(?:(?:Shift|Ctrl|Alt)\+)?(?:[A-WYZ0-9/]|F\d{1,2}|LMB|RMB|MMB|Mouse \d|Chuột [^\]]+|Esc|Tab|Enter|Space|Shift|Ctrl|Alt)(?:\]|:)",
        RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    [Fact]
    public void LocaleKeyPlaceholders_NameARealAction()
    {
        List<string> violations = [];
        foreach (string path in LocaleFiles())
        {
            foreach (Match match in Regex.Matches(File.ReadAllText(path), @"\{key_([a-z0-9_]*)\}", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)))
            {
                if (!KeyBindings.TryGetAction(match.Groups[1].Value, out _))
                {
                    violations.Add($"{RepositoryLayout.Relative(path)}: {match.Value}");
                }
            }
        }

        Violations.ShouldBeEmpty(violations, "a {key_<action>} placeholder names an action of KeyBindings, or the hint shows the braces");
    }

    private static IEnumerable<string> LocaleFiles() =>
        Directory.EnumerateFiles(Path.Combine(RepositoryLayout.Root, "resources", "localization"), "*.ini")
            .OrderBy(p => p, StringComparer.Ordinal);
}
