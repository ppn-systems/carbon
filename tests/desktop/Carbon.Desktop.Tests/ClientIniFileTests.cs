// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Configuration.Ini;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client's own INI files: the locale manifest and the user settings (ADR-023 D1).</summary>
public sealed class ClientIniFileTests
{
    [Fact]
    public void LocaleManifest_FromIni_ReadsLocalesAndFontStacks()
    {
        IniDocument doc = IniDocument.Parse("[general]\ndefault = en\nwordmark = w.ttf@16\n[locale.en]\nname = English\nfonts = a.ttf@16, b.ttf@12.5\n[locale.vi]\nname = Tiếng Việt\nfonts = b.ttf@20\n");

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

    [Fact]
    public void UiSettings_SaveAndLoad_RoundTripsLanguageThroughSettingsIni()
    {
        string path = Path.Combine(Path.GetTempPath(), $"carbon-settings-{Guid.NewGuid():N}.ini");
        try
        {
            new UiSettings { Language = "vi", CameraZoomPreset = 0, ShowMinimap = true }.Save(path);

            string text = File.ReadAllText(path);
            UiSettings loaded = UiSettings.LoadOrDefault(path);

            text.Should().Contain("[general]").And.Contain("language = vi");
            loaded.Language.Should().Be("vi");
            loaded.CameraZoomPreset.Should().Be(0);
            loaded.ShowMinimap.Should().BeTrue();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void UiSettings_LoadOrDefault_MalformedFileFallsBackToDefaults()
    {
        string path = Path.Combine(Path.GetTempPath(), $"carbon-settings-{Guid.NewGuid():N}.ini");
        try
        {
            File.WriteAllText(path, "[general]\nthis line is broken\n");

            UiSettings loaded = UiSettings.LoadOrDefault(path);

            loaded.Language.Should().BeEmpty();
            loaded.CameraZoomPreset.Should().Be(2);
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
        defaults.ShowMinimap.Should().BeTrue();
        defaults.ShowCombatNumbers.Should().BeTrue();
        defaults.ScreenShake.Should().BeTrue();
        defaults.ReduceFlashes.Should().BeFalse();
        defaults.CameraZoomPreset.Should().Be(2);
        defaults.GraphicsQuality.Should().Be(GraphicsQuality.High);
        defaults.EffectiveGraphicsQuality.Should().Be(GraphicsQuality.High);
        defaults.UiScaleChoice.Should().BeNull();
        defaults.Language.Should().BeEmpty();
        defaults.PixelArtMode.Should().BeTrue();
        defaults.PixelScaleChoice.Should().BeNull();

        string path = Path.Combine(Path.GetTempPath(), $"carbon-defaults-{Guid.NewGuid():N}.ini");
        try
        {
            UiSettings custom = UiSettings.LoadOrDefault(path);
            custom.GraphicsQuality = GraphicsQuality.Low;
            custom.CameraZoomPreset = 0;
            custom.Save(); // uses recorded SourcePath cleanly

            UiSettings reloaded = UiSettings.LoadOrDefault(path);
            reloaded.GraphicsQuality.Should().Be(GraphicsQuality.Low);
            reloaded.EffectiveGraphicsQuality.Should().Be(GraphicsQuality.Low);
            reloaded.CameraZoomPreset.Should().Be(0);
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
