// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Configuration.Ini;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client's own INI files: the locale manifest and the user settings (ADR-023 D1).</summary>
public sealed class ClientIniFileTests
{
    [Fact]
    public void LocaleManifest_FromIni_ReadsLocalesAndFontStacks()
    {
        IniDocument doc = IniDocument.Parse("[general]\ndefault = en\nwordmark = w.ttf@16\n[locale.en]\nname = English\nfonts = a.ttf@16, b.ttf@12.5\ngroup = ,\ndecimal = .\ndate = yyyy-MM-dd\n[locale.vi]\nname = Tiếng Việt\nfonts = b.ttf@20\ngroup = .\ndecimal = ,\ndate = dd/MM/yyyy\n");

        LocaleManifest manifest = LocaleManifest.FromIni(doc);

        manifest.DefaultLocale.Should().Be("en");
        manifest.Locales.Should().HaveCount(2);
        manifest.Locales[0].Fonts.Should().HaveCount(2);
        manifest.Locales[0].Fonts[1].File.Should().Be("b.ttf");
        manifest.Locales[0].Fonts[1].PixelSize.Should().Be(12.5f);
        manifest.Locales[1].NativeName.Should().Be("Tiếng Việt");
    }

    [Fact]
    public void LocaleManifest_FromIni_RejectsMalformedFontEntry()
    {
        IniDocument doc = IniDocument.Parse("[general]\nwordmark = w.ttf@16\n[locale.en]\nname = English\nfonts = a.ttf\n");

        Action read = () => LocaleManifest.FromIni(doc);

        read.Should().Throw<IniFormatException>().WithMessage("*file@pixelSize*");
    }

    [Theory]
    [InlineData("decimal = .\n")]
    [InlineData("group = ,\n")]
    [InlineData("group = .\ndecimal = .\n")]
    public void LocaleManifest_FromIni_RejectsAMissingOrDoubledNumberMark(string marks)
    {
        IniDocument doc = IniDocument.Parse("[general]\nwordmark = w.ttf@16\n[locale.en]\nname = English\nfonts = a.ttf@16\n" + marks);

        Action read = () => LocaleManifest.FromIni(doc);

        read.Should().Throw<IniFormatException>();
    }

    [Fact]
    public void A_language_without_date_is_refused_by_name()
    {
        IniDocument doc = IniDocument.Parse("[general]\nwordmark = w.ttf@16\n[locale.en]\nname = English\nfonts = a.ttf@16\ngroup = ,\ndecimal = .\n");

        Action read = () => LocaleManifest.FromIni(doc);

        read.Should().Throw<IniFormatException>().WithMessage("*[locale.en]*'date'*");
    }

    [Fact]
    public void UiSettings_SaveAndLoad_RoundTripsLanguageThroughSettingsIni()
    {
        string path = Path.Combine(Path.GetTempPath(), $"carbon-settings-{Guid.NewGuid():N}.ini");
        try
        {
            UiSettingsStore store = new(path);
            store.Settings.General.Language = "vi";
            (store.Settings.Display.CameraZoomPreset, store.Settings.Display.ShowMinimap) = (0, true);
            store.SaveAll();

            string text = File.ReadAllText(path);
            UiSettings loaded = SettingsFiles.Load(path);

            text.Should().Contain("general.language = vi");
            loaded.General.Language.Should().Be("vi");
            loaded.Display.CameraZoomPreset.Should().Be(0);
            loaded.Display.ShowMinimap.Should().BeTrue();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void UiSettings_LoadOrDefault_AFileOfBrokenLinesGivesDefaults()
    {
        string path = Path.Combine(Path.GetTempPath(), $"carbon-settings-{Guid.NewGuid():N}.ini");
        try
        {
            File.WriteAllText(path, "this line is broken\n");

            UiSettings loaded = SettingsFiles.Load(path);

            loaded.General.Language.Should().BeEmpty();
            loaded.Display.CameraZoomPreset.Should().Be(2);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void UiSettings_DefaultValues_MatchRecommendedPresetAndPersistRoundTrip()
    {
        UiSettings defaults = new();
        defaults.Display.ShowMinimap.Should().BeTrue();
        defaults.Display.ShowCombatNumbers.Should().BeTrue();
        defaults.Display.ScreenShake.Should().BeTrue();
        defaults.Display.ReduceFlashes.Should().BeFalse();
        defaults.Display.CameraZoomPreset.Should().Be(2);
        defaults.Display.GraphicsQuality.Should().BeNull();
        defaults.Display.UiScaleChoice.Should().BeNull();
        defaults.General.Language.Should().BeEmpty();
        defaults.Display.PixelArtMode.Should().BeTrue();
        defaults.Display.PixelScaleChoice.Should().BeNull();

        string path = Path.Combine(Path.GetTempPath(), $"carbon-defaults-{Guid.NewGuid():N}.ini");
        try
        {
            UiSettingsStore store = new(path);
            UiSettings custom = store.Settings;
            custom.Display.GraphicsQuality = GraphicsQuality.Low;
            custom.Display.CameraZoomPreset = 0;
            store.SaveAll();

            UiSettings reloaded = SettingsFiles.Load(path);
            reloaded.Display.GraphicsQuality.Should().Be(GraphicsQuality.Low);
            reloaded.Display.CameraZoomPreset.Should().Be(0);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
