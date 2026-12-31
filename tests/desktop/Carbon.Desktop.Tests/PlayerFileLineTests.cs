// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>One line is one fact: a broken line of the settings or hero's file takes nothing with it.</summary>
public sealed class PlayerFileLineTests : IDisposable
{
    private const string Hero = "0123456789abcdef0123456789abcdef";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"carbon-lines-{Guid.NewGuid():N}");

    public PlayerFileLineTests() => _ = Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Theory]
    [InlineData("nonsense")]
    [InlineData("[audio]")]
    [InlineData("audio.unknown = 1")]
    [InlineData("unknown.music = true")]
    [InlineData("audio.music_volume = loud")]
    [InlineData("general.language = en")]
    [InlineData("audio.music = maybe")]
    [InlineData("= 4")]
    public void Settings_ABrokenLine_LosesNoOtherLineAndKeepsACopy(string broken)
    {
        string path = this.Write("settings.ini", "general.language = vi", broken, "display.camera_zoom = 0", "audio.sfx_volume = 15");
        byte[] old = File.ReadAllBytes(path);
        using StringWriter report = new();

        UiSettingsStore store = new(path, report);

        UiSettings settings = store.Settings;
        (settings.General.Language, settings.Display.CameraZoomPreset, settings.Audio.SfxVolume).Should().Be(("vi", 0, 15));
        report.ToString().Should().Contain("settings.ini:2:");

        store.Save(settings.Display);

        File.ReadAllLines(path).Should().Contain(["general.language = vi", "audio.sfx_volume = 15", "display.camera_zoom = 0"])
            .And.NotContain(broken);
        File.ReadAllBytes(path + ".bak").Should().Equal(old);
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("[hero]")]
    [InlineData("hero.unknown = 1")]
    [InlineData("pins.not-a-character = 1")]
    [InlineData("training." + Hero + " = 1")]
    [InlineData("hero.name = someone")]
    public void Heroes_ABrokenLine_LosesNoOtherLineAndKeepsACopy(string broken)
    {
        string path = this.Write("heroes.ini", "hero.name = kestrel", broken, "favorites." + Hero + " = 7", "pins." + Hero + " = 3,4");
        byte[] old = File.ReadAllBytes(path);
        using StringWriter report = new();

        HeroStore heroes = new(path, report);

        heroes.Profile.Name.Should().Be("kestrel");
        heroes.Favorites.TryGet(Guid.ParseExact(Hero, "n"), out HashSet<uint>? favorites).Should().BeTrue();
        favorites.Should().Equal(7U);
        heroes.Pins.TryGet(Guid.ParseExact(Hero, "n"), out List<uint>? pins).Should().BeTrue();
        pins.Should().Equal(3U, 4U);
        report.ToString().Should().Contain("heroes.ini:2:");

        heroes.Save(heroes.Profile);

        File.ReadAllLines(path).Should().Contain(["hero.name = kestrel", "favorites." + Hero + " = 7", "pins." + Hero + " = 3,4"])
            .And.NotContain(broken);
        File.ReadAllBytes(path + ".bak").Should().Equal(old);
    }

    [Theory]
    [InlineData("audio.device = speakers\\")]
    [InlineData("audio.device = [display]")]
    public void Settings_ALineThatLooksLikeItGoesOn_DoesNotTakeTheNext(string line)
    {
        string path = this.Write("settings.ini", line, "audio.sfx_volume = 15");

        new UiSettingsStore(path).Settings.Audio.SfxVolume.Should().Be(15);
    }

    [Fact]
    public void Settings_ALineThatIsNotText_IsReportedAndTheOthersAreRead()
    {
        string path = Path.Combine(_directory, "settings.ini");
        File.WriteAllBytes(path, [.. "general.language = vi\n"u8, .. new byte[] { 0x3B, 0xFF, 0x0A }, .. "audio.sfx_volume = 15\n"u8]);
        using StringWriter report = new();

        UiSettings settings = new UiSettingsStore(path, report).Settings;

        (settings.General.Language, settings.Audio.SfxVolume).Should().Be(("vi", 15));
        report.ToString().Should().Contain("settings.ini:2:");
    }

    [Fact]
    public void Save_OfOneGroup_LeavesEveryOtherLineAsItStands()
    {
        string path = this.Write("settings.ini", "; mine", "audio.sfx_volume=015", "display.camera_zoom = 1", "window.size = 1600x900");
        UiSettingsStore store = new(path);
        store.Settings.Display.CameraZoomPreset = 0;
        store.Settings.Audio.SfxVolume = 90;

        store.Save(store.Settings.Display);

        string[] lines = File.ReadAllLines(path);
        lines.Should().Contain(["; mine", "audio.sfx_volume=015", "display.camera_zoom = 0", "window.size = 1600x900"]);
        lines.Where(static line => line.StartsWith("audio.", StringComparison.Ordinal)).Should().ContainSingle();
        File.Exists(path + ".bak").Should().BeFalse("every line could be used");
    }

    private string Write(string file, params string[] lines)
    {
        string path = Path.Combine(_directory, file);
        File.WriteAllText(path, string.Join('\n', lines) + "\n", new UTF8Encoding(false));
        return path;
    }

    [Fact]
    public void Save_MarksOfTwoClientsOnOneFile_KeepsBothCharactersLines()
    {
        string path = Path.Combine(Path.GetTempPath(), $"carbon-heroes-{Guid.NewGuid():N}.ini");
        try
        {
            HeroStore first = new(path);
            HeroStore second = new(path);
            Guid mine = Guid.NewGuid();
            Guid theirs = Guid.NewGuid();

            CharacterMarks marks = new();
            marks.Bind(first, mine);
            marks.ToggleFavorite(7).Should().BeTrue();
            CharacterMarks others = new();
            others.Bind(second, theirs);
            others.ToggleFavorite(9).Should().BeTrue();
            marks.ToggleFavorite(8).Should().BeTrue();

            File.ReadAllLines(path).Should().Contain(
                [$"favorites.{mine:n} = 7,8", $"favorites.{theirs:n} = 9"]);
            marks.ToggleFavorite(7).Should().BeFalse();
            marks.ToggleFavorite(8).Should().BeFalse();
            File.ReadAllText(path).Should().NotContain($"favorites.{mine:n}").And.Contain($"favorites.{theirs:n} = 9");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Save_HeroWithoutAppearanceOptions_IsReadBackWithoutAComplaint()
    {
        string path = Path.Combine(Path.GetTempPath(), $"carbon-heroes-{Guid.NewGuid():N}.ini");
        try
        {
            HeroStore heroes = new(path);
            heroes.Profile.Look = new CharacterLook(1, 0, []);
            heroes.Save(heroes.Profile);
            using StringWriter diagnostics = new();

            HeroStore read = new(path, diagnostics);

            diagnostics.ToString().Should().BeEmpty();
            read.Profile.Look.ToOptionArray().Should().BeEmpty();
        }
        finally
        {
            File.Delete(path);
        }
    }
}
