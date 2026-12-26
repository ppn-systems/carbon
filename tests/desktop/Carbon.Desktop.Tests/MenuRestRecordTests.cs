// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Scenes;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What the title, profile, mods, language, options, joining and loading screens draw, and what the keys and clicks of the profile
/// and mods screens do. <c>TestData/menu-rest.txt</c> holds the expected report; a picture is a digest of what one frame
/// sends to the device.
/// </summary>
[Collection("GameText")]
public sealed class MenuRestRecordTests : IDisposable
{
    private static readonly string s_expected = Path.Combine(
        RepositoryPaths.Root, "tests", "desktop", "Carbon.Desktop.Tests", "TestData", "menu-rest.txt");

    public void Dispose() => _ = GameText.Initialize("en");

    [Theory]
    [InlineData("en", 1280, 720)]
    [InlineData("en", 1920, 1080)]
    [InlineData("vi", 1280, 720)]
    [InlineData("vi", 1920, 1080)]
    public void Profile_DrawsWhatItDrew(string language, int width, int height)
    {
        StringBuilder report = new();
        void Shot(string name, params string[] steps) => Picture(report, language, width, height, "profile", name, null, steps);

        Shot("opened");
        for (int tabs = 1; tabs <= 7; tabs++)
        {
            Shot($"focus {tabs}", [.. Enumerable.Repeat("Tab", tabs)]);
        }

        Shot("name refused", "click:760,195", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "type:a", "Enter");
        Shot("character refused", "click:760,195", "type:!");
        Shot("six options scrolled", "Tab", "Right", "move:800,420", "wheel:-1", "wheel:-1");
        Shot("three bodies", "Tab", "Right", "Tab");
        Shot("hover save", "move:520,660");
        Check($"pictures profile {language} {width}", report);
    }

    [Theory]
    [InlineData("en", 1280, 720)]
    [InlineData("en", 1920, 1080)]
    [InlineData("vi", 1280, 720)]
    [InlineData("vi", 1920, 1080)]
    public void Mods_DrawsWhatItDrew(string language, int width, int height)
    {
        StringBuilder report = new();
        void Shot(string name, Action<MenuRecordStage> set, params string[] steps) => Picture(report, language, width, height, "mods", name, set, steps);

        Shot("empty", _ => { });
        Shot("many", s => s.Packs(24));
        Shot("scrolled", s => s.Packs(24), "move:300,300", "wheel:-1", "wheel:-1");
        Shot("search", s => s.Packs(4), "type:pack_01");
        Shot("search finds nothing", s => s.Packs(4), "type:zzz");
        for (int tabs = 1; tabs <= 6; tabs++)
        {
            Shot($"focus {tabs}", s => s.Packs(4), [.. Enumerable.Repeat("Tab", tabs)]);
        }

        Shot("locked", s =>
        {
            s.Packs(2);
            s.ServerPack("realm_pack");
        });
        Shot("left out", s =>
        {
            s.Packs(2);
            s.BrokenPack("broken");
        });
        Check($"pictures mods {language} {width}", report);
    }

    [Theory]
    [InlineData("en", 1280, 720)]
    [InlineData("en", 1920, 1080)]
    [InlineData("vi", 1280, 720)]
    [InlineData("vi", 1920, 1080)]
    public void OtherScreens_DrawWhatTheyDrew(string language, int width, int height)
    {
        StringBuilder report = new();
        void Shot(string screen, string name, Action<MenuRecordStage>? set, params string[] steps) => Picture(report, language, width, height, screen, name, set, steps);

        Shot("title", "title", null);
        Shot("title", "title downloading", s => s.Downloading());
        Shot("language", "language", null);
        Shot("options", "options", null);
        Shot("join", "joining", null);
        Shot("options", "options downloading", s => s.Downloading());
        Shot("loading", "loading", null);
        Check($"pictures others {language} {width}", report);
    }

    [Fact]
    public void Profile_KeysAndClicks_DoWhatTheyDid()
    {
        StringBuilder report = new();
        Play(report, "profile", "keys", null, "Tab", "Right", "Left", "Tab", "Right", "Tab", "Right", "Tab", "Left", "Down", "Tab", "STab", "STab", "Enter", "Space");
        Play(report, "profile", "turn", null, "Q", "E", "E", "Tab", "Q", "click:760,195", "Q", "type:bc");
        Play(report, "profile", "save by key", null, "click:760,195", "type:xy", "Enter");
        Play(report, "profile", "name refused", null, "click:760,195", "type:!", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Enter", "type:ab", "KpEnter");
        Play(report, "profile", "clicks", null, "click:900,310", "click:985,350", "click:985,390", "click:620,350", "click:340,490", "click:480,490", "click:480,490", "click:900,270", "click:985,270", "move:800,420", "wheel:-1", "wheel:-1", "wheel:-1", "wheel:1", "move:520,660", "click:520,660");
        Play(report, "profile", "escape", null, "Tab", "Right", "Esc");
        Play(report, "profile", "cancel", null, "click:760,660");
        Check("profile", report);
    }

    // The roll is not the record's to repeat, so this only holds that the button changes the look and is heard.
    [Fact]
    public void Profile_RandomizeClick_ChangesTheLook()
    {
        using MenuRecordStage stage = Stage("en", 1280, 720);
        MenuScene scene = stage.Screen("profile");
        string before = stage.Standing(scene);
        string after = before;
        for (int i = 0; i < 20 && after.Contains(" look=1/0/0000 ", StringComparison.Ordinal); i++)
        {
            stage.Send(scene, "click:340,533");
            after = stage.Standing(scene);
        }

        before.Should().Contain(" look=1/0/0000 ");
        after.Should().NotContain(" look=1/0/0000 ").And.Contain("click");
    }

    [Fact]
    public void Mods_KeysAndClicks_DoWhatTheyDid()
    {
        static void Four(MenuRecordStage s) => s.Packs(4);

        StringBuilder report = new();
        Play(report, "mods", "search", Four, "type:pack_0", "type:3", "Back", "Space", "Enter", "STab");
        Play(report, "mods", "tab", Four, "Tab", "Tab", "Tab", "Tab", "Tab", "Tab", "STab", "STab");
        Play(report, "mods", "move by key", Four, "Tab", "Down", "Enter", "Space", "Left", "Down", "Right", "Esc");
        Play(report, "mods", "refresh keeps choices", Four, "Tab", "Enter", "Tab", "Tab", "Tab", "Enter");
        Play(report, "mods", "done by button", Four, "click:200,200", "Tab", "Tab", "Tab", "Tab", "Tab", "Enter");
        Play(report, "mods", "enter with nothing focused", Four, "click:640,400", "Enter");
        Play(report, "mods", "double click", Four, "dbl:400,185", "dbl:900,185");
        Play(report, "mods", "emblem", Four, "click:135,185", "click:679,185");
        Play(report, "mods", "locked", s =>
        {
            s.Packs(2);
            s.ServerPack("realm_pack");
        }, "dbl:900,185", "Tab", "Tab", "Tab", "Enter");
        Play(report, "mods", "left out", s =>
        {
            s.Packs(2);
            s.BrokenPack("broken");
        }, "Tab", "Enter");
        Check("mods", report);
    }

    private static MenuRecordStage Stage(string language, int width, int height)
    {
        _ = GameText.Initialize(language);
        return new MenuRecordStage(width, height, 3, 1);
    }

    private static void Play(StringBuilder report, string screen, string name, Action<MenuRecordStage>? set, params string[] steps)
    {
        using MenuRecordStage stage = Stage("en", 1280, 720);
        set?.Invoke(stage);
        MenuScene scene = stage.Screen(screen);
        _ = report.Append("-- ").Append(name).Append('\n').Append("opened ").Append(stage.Standing(scene)).Append('\n');
        foreach (string step in steps)
        {
            stage.Send(scene, step);
            _ = report.Append(step).Append(' ').Append(stage.Standing(scene)).Append('\n');
        }
    }

    // Taken after a frame more, so a text that follows its state one frame later is the same picture.
    private static void Picture(StringBuilder report, string language, int width, int height, string screen, string name, Action<MenuRecordStage>? set, string[] steps)
    {
        using MenuRecordStage stage = Stage(language, width, height);
        set?.Invoke(stage);
        MenuScene scene = stage.Screen(screen);
        foreach (string step in steps)
        {
            stage.Send(scene, step);
        }

        stage.Frame(scene);
        _ = report.Append(CultureInfo.InvariantCulture, $"{name}: {stage.Picture(scene)}\n");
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
