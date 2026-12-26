// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Ui.Menu;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What the keys and clicks of the title and the language screen do, and what their stops and a search draw.
/// <c>TestData/title-language.txt</c> holds the expected report.
/// </summary>
[Collection("GameText")]
public sealed class TitleLanguageRecordTests : IDisposable
{
    private const string SearchBox = "click:640,73";
    private const string DoneButton = "click:640,644";

    private static readonly string s_expected = Path.Combine(
        RepositoryPaths.Root, "tests", "desktop", "Carbon.Desktop.Tests", "TestData", "title-language.txt");

    public void Dispose() => _ = GameText.Initialize("en");

    [Fact]
    public void Title_KeysAndClicks_DoWhatTheyDid()
    {
        StringBuilder report = new();
        Play(report, "keys", s => s.Title(), "Tab", "Tab", "Tab", "Tab", "Tab", "Tab", "STab", "STab", "Down", "Right", "Up", "Left");
        for (int stop = 0; stop < 6; stop++)
        {
            string[] walk = [.. Enumerable.Repeat("Tab", stop)];
            Play(report, $"enter {stop}", s => s.Title(), [.. walk, "Enter"]);
            Play(report, $"space {stop}", s => s.Title(), [.. walk, "Space"]);
        }

        Play(report, "keypad", s => s.Title(), "Tab", "KpEnter");
        Play(report, "escape", s => s.Title(), "Esc");
        foreach (StartMenuAction action in Enum.GetValues<StartMenuAction>())
        {
            ClickOn(report, action);
        }

        Play(report, "unsaved notice", s => s.Title(unsaved: true), "Tab", "Space", "Down", "Enter", "Tab");
        Play(report, "unsaved notice escape", s => s.Title(unsaved: true), "Esc", "Tab");
        SignIn(report, "sign-in waits and fails", succeeds: false);
        SignIn(report, "sign-in succeeds", succeeds: true);
        Check("title", report);
    }

    [Fact]
    public void Language_KeysAndClicks_DoWhatTheyDid()
    {
        StringBuilder report = new();
        Play(report, "keys", s => s.Language(), "Down", "Down", "Up", "Tab", "Tab", "Tab", "Tab", "Tab", "STab", "STab", "STab");
        for (int stop = 0; stop < 4; stop++)
        {
            string[] walk = [.. Enumerable.Repeat("Tab", stop)];
            Play(report, $"enter {stop}", s => s.Language(), [.. walk, "Enter"]);
            Play(report, $"space {stop}", s => s.Language(), [.. walk, "Space"]);
        }

        Play(report, "keypad", s => s.Language(), "Down", "KpEnter");
        Play(report, "escape", s => s.Language(), "Esc");
        Play(report, "click a row", s => s.Language(), "click:640,194", "click:640,142");
        Play(report, "done by click", s => s.Language(), DoneButton);
        Play(report, "search with one hit", s => s.Language(), SearchBox, "type:vi", "Down", "Enter", "Enter");
        Play(report, "search with two hits", s => s.Language(), SearchBox, "type:i", "Down", "Enter", "Enter", "Back");
        Play(report, "search kept", s => s.Language(), SearchBox, "type:i", "Enter", "Enter", "Space");
        Play(report, "search with no hit", s => s.Language(), SearchBox, "type:zz", "Enter", "Down", "Tab", "Enter");
        Play(report, "first start by escape", s => s.Language(firstStart: true), "Esc");
        Play(report, "first start by done", s => s.Language(firstStart: true), DoneButton);
        Play(report, "first start by key on done", s => s.Language(firstStart: true), "STab", "STab", "Enter");
        Play(report, "first start picked then left", s => s.Language(firstStart: true), "Down", "Enter", "Esc");
        Check("language", report);
    }

    [Theory]
    [InlineData("en", 1280, 720)]
    [InlineData("en", 1920, 1080)]
    [InlineData("vi", 1280, 720)]
    [InlineData("vi", 1920, 1080)]
    public void TitleAndLanguage_DrawWhatTheyDrew(string language, int width, int height)
    {
        StringBuilder report = new();
        void Shot(string name, Func<MenuRecordStage, MenuScene> open, params string[] steps)
        {
            using MenuRecordStage stage = Stage(language, width, height);
            MenuScene scene = open(stage);
            foreach (string step in steps)
            {
                stage.Send(scene, step);
            }

            stage.Frame(scene);
            _ = report.Append(CultureInfo.InvariantCulture, $"{name}: {stage.Picture(scene)}\n");
        }

        for (int stop = 0; stop < 6; stop++)
        {
            Shot($"title focus {stop}", s => s.Title(), [.. Enumerable.Repeat("Tab", stop)]);
        }

        Shot("language opened", s => s.Language());
        for (int stop = 1; stop < 4; stop++)
        {
            Shot($"language stop {stop}", s => s.Language(), [.. Enumerable.Repeat("Tab", stop)]);
        }

        Shot("language search box", s => s.Language(), SearchBox);
        Shot("language search one", s => s.Language(), SearchBox, "type:vi");
        Shot("language search two", s => s.Language(), SearchBox, "type:i");
        Shot("language search none", s => s.Language(), SearchBox, "type:zz");
        Check($"pictures {language} {width}", report);
    }

    private static void ClickOn(StringBuilder report, StartMenuAction action)
    {
        _ = GameText.Initialize("en");
        using MenuRecordStage stage = new(1280, 720, 3, 1);
        MenuScene title = stage.Title();
        string click = MenuRecordStage.Click(title, action);
        stage.Send(title, click);
        _ = report.Append(CultureInfo.InvariantCulture, $"-- click {action}\n{click} {stage.Place(title)}\n");
    }

    private static MenuRecordStage Stage(string language, int width, int height)
    {
        _ = GameText.Initialize(language);
        return new MenuRecordStage(width, height, 3, 1, autoLogin: false);
    }

    private static void Play(StringBuilder report, string name, Func<MenuRecordStage, MenuScene> open, params string[] steps)
    {
        using MenuRecordStage stage = Stage("en", 1280, 720);
        MenuScene scene = open(stage);
        _ = report.Append("-- ").Append(name).Append('\n').Append("opened ").Append(stage.Place(scene)).Append('\n');
        foreach (string step in steps)
        {
            stage.Send(scene, step);
            _ = report.Append(step).Append(' ').Append(stage.Place(scene)).Append('\n');
        }

        _ = GameText.Initialize("en");
    }

    private static void SignIn(StringBuilder report, string name, bool succeeds)
    {
        _ = GameText.Initialize("en");
        using MenuRecordStage stage = new(1280, 720, 3, 1, autoLogin: true);
        MenuScene scene = stage.SigningIn();
        _ = report.Append("-- ").Append(name).Append('\n').Append("opened ").Append(stage.Place(scene)).Append('\n');
        void Send(string step)
        {
            stage.Send(scene, step);
            _ = report.Append(step).Append(' ').Append(stage.Place(scene)).Append('\n');
        }

        Send("Enter");
        Send(MenuRecordStage.Click(scene, StartMenuAction.Options));
        Send("Tab");
        Send("Tab");
        Send("Tab");
        Send("Tab");
        Send("Enter");
        Send("STab");
        stage.SignInEnds(scene, succeeds);
        _ = report.Append("ended ").Append(stage.Place(scene)).Append('\n');
        if (!succeeds)
        {
            Send("Enter");
        }
    }

    // A section of the expected report is "== name" and the lines up to the next one.
    private static void Check(string name, StringBuilder actual)
    {
        string header = $"== {name}\n";
        string text = File.Exists(s_expected) ? File.ReadAllText(s_expected).ReplaceLineEndings("\n") : string.Empty;
        string record = header + actual.ToString().ReplaceLineEndings("\n");
        int from = text.IndexOf(header, StringComparison.Ordinal);
        from.Should().BeGreaterThanOrEqualTo(0, "the report has a section {0}", name);
        int to = text.IndexOf("\n== ", from + header.Length, StringComparison.Ordinal);
        record.Should().Be(to < 0 ? text[from..] : text[from..(to + 1)]);
    }
}
