// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Settings;
using Carbon.Testing;
using FluentAssertions;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What every settings page shows and does, in the menu and over a world: its texts, its rectangles, its keyboard stops,
/// and what a click on each row and hub tile changes. <c>TestData/settings-pages.txt</c> holds the expected report.
/// </summary>
[Collection("GameText")]
public sealed class SettingsPagesBaselineTests : IDisposable
{
    private static readonly string s_expected = Path.Combine(
        RepositoryPaths.Root, "tests", "desktop", "Carbon.Desktop.Tests", "TestData", "settings-pages.txt");

    private readonly SettingsPagesStage _stage;

    public SettingsPagesBaselineTests()
    {
        _ = GameText.Initialize("en");
        _stage = new SettingsPagesStage();
    }

    public void Dispose()
    {
        _stage.Dispose();
        _ = GameText.Initialize("en");
    }

    public static TheoryData<string> Cases()
    {
        TheoryData<string> cases = [];
        foreach (bool solo in (bool[])[false, true])
        {
            foreach (bool run in (bool[])[false, true])
            {
                cases.Add($"world {SettingsPage.Menu} solo={solo} run={run}");
            }

            foreach (SettingsPage page in (SettingsPage[])[SettingsPage.Options, SettingsPage.Audio, SettingsPage.Controls, SettingsPage.Mods])
            {
                cases.Add($"world {page} solo={solo} run=False");
            }
        }

        cases.Add($"world {SettingsPage.Account} solo=False run=False");
        cases.Add("menu hub");
        cases.Add($"menu {SettingsPage.Options}");
        cases.Add($"menu {SettingsPage.Audio}");
        cases.Add($"menu {SettingsPage.Controls}");
        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Page_ShowsAndDoesWhatItDid(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        string[] words = name.Split(' ');
        string actual = words[0] == "world"
            ? this.World(Enum.Parse<SettingsPage>(words[1]), words[2] == "solo=True", words[3] == "run=True")
            : this.Menu(words[1] == "hub" ? null : Enum.Parse<SettingsPage>(words[1]));

        Section(name).Should().Be(actual.ReplaceLineEndings("\n"));
    }

    private static string Section(string name)
    {
        string all = File.ReadAllText(s_expected).ReplaceLineEndings("\n");
        int start = all.IndexOf($"== {name}\n", StringComparison.Ordinal);
        if (start < 0)
        {
            return string.Empty;
        }

        start += name.Length + 4;
        int end = all.IndexOf("\n== ", start, StringComparison.Ordinal);
        return end < 0 ? all[start..] : all[start..(end + 1)];
    }

    private string World(SettingsPage page, bool solo, bool run)
    {
        StringBuilder report = new();
        using SettingsPagesWorld shown = new(_stage, page, solo, run);
        IReadOnlyList<Graphics.Batching.Common.RectangleF> stops = shown.Stops();
        _ = report.Append("stops ").AppendLine(SettingsPagesStage.Rects(stops));
        _ = report.Append(shown.Draw(_stage));

        foreach (Graphics.Batching.Common.RectangleF rect in shown.Sliders().Concat(stops))
        {
            using SettingsPagesWorld fresh = new(_stage, page, solo, run);
            _ = fresh.Stops();
            Dictionary<string, string> before = SettingsPagesStage.Values(fresh.Settings);
            SettingsModalAction action = fresh.Click(SettingsPagesStage.Center(rect));
            _ = report.Append("click ").Append(SettingsPagesStage.Rects([rect]))
                .Append(' ').Append(action)
                .Append(" page=").Append(fresh.Page)
                .Append(' ').Append(fresh.Question)
                .Append(" now:").Append(SettingsPagesStage.Changes(before, SettingsPagesStage.Values(fresh.Settings)))
                .Append(" saved:").Append(SettingsPagesStage.Changes(before, SettingsPagesStage.Values(SettingsPagesStage.Load(fresh.Path))))
                .Append(" window:").AppendLine(SettingsPagesStage.WindowCalls(fresh.Window));
            if (fresh.Question.Length > 0)
            {
                _ = report.Append(fresh.Draw(_stage));
            }

            _ = GameText.Initialize("en");
        }

        return report.ToString();
    }

    private string Menu(SettingsPage? page)
    {
        StringBuilder report = new();
        using SettingsPagesMenu shown = new(_stage);
        shown.Open(page);
        List<Graphics.Batching.Common.RectangleF> targets = [];
        if (page is { } open)
        {
            targets.AddRange(shown.Stops(open));
            _ = report.Append("stops ").AppendLine(SettingsPagesStage.Rects(targets));
            _ = report.Append(shown.Draw(_stage, open));
        }
        else
        {
            foreach ((string text, Graphics.Batching.Common.RectangleF bounds) in shown.Tiles())
            {
                targets.Add(bounds);
                _ = report.Append("tile ").Append(SettingsPagesStage.Rects([bounds])).Append(' ').AppendLine(text);
            }
        }

        foreach (Graphics.Batching.Common.RectangleF rect in targets)
        {
            using SettingsPagesMenu fresh = new(_stage);
            fresh.Open(page);
            Dictionary<string, string> before = SettingsPagesStage.Values(SettingsPagesStage.Load(fresh.Path));
            fresh.Click(SettingsPagesStage.Center(rect));
            _ = report.Append("click ").Append(SettingsPagesStage.Rects([rect]))
                .Append(" page=").Append(fresh.Page)
                .Append(" scenes=").Append(fresh.Changes)
                .Append(" saved:").Append(SettingsPagesStage.Changes(before, SettingsPagesStage.Values(SettingsPagesStage.Load(fresh.Path))))
                .Append(" window:").Append(SettingsPagesStage.WindowCalls(fresh.Window));
            if (page is null)
            {
                _ = report.Append(" tiles:").Append(string.Join('|', fresh.Page == "Hub" ? fresh.Tiles().Select(static t => t.Text) : []));
            }

            _ = report.AppendLine();
            _ = GameText.Initialize("en");
        }

        if (page == SettingsPage.Audio)
        {
            for (int stop = 0; stop < 5; stop++)
            {
                using SettingsPagesMenu keys = new(_stage);
                keys.Open(page);
                Dictionary<string, string> before = SettingsPagesStage.Values(SettingsPagesStage.Load(keys.Path));
                for (int i = 0; i <= stop; i++)
                {
                    keys.Press(Key.Tab);
                }

                keys.Press(Key.Left);
                _ = report.Append("left on stop ").Append(stop).Append(" saved:")
                    .AppendLine(SettingsPagesStage.Changes(before, SettingsPagesStage.Values(SettingsPagesStage.Load(keys.Path))));
            }
        }

        return report.ToString();
    }
}
