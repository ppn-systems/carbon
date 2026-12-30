// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Pixel-art render mode (ADR-051): the Auto pixel scale, camera snapping to the low-resolution grid, and the persisted
/// settings. All headless: no GL context is needed.
/// </summary>
public sealed class PixelArtModeTests
{
    [Fact]
    public void AutoPixelScale_1080p_Is3() => PixelArtPolicy.AutoScale(1080).Should().Be(3);

    [Fact]
    public void AutoPixelScale_720p_Is2() => PixelArtPolicy.AutoScale(720).Should().Be(2);

    [Fact]
    public void AutoPixelScale_2160p_Is6() => PixelArtPolicy.AutoScale(2160).Should().Be(6);

    [Theory]
    [InlineData(0, 0, 3)]
    [InlineData(0, 720, 2)]
    [InlineData(1280, 0, 2)]
    [InlineData(5, 5, 6)]
    public void SceneSize_EmptyOrTinyViewport_IsNeverZero(int width, int height, int pixelScale)
    {
        (int sceneWidth, int sceneHeight) = PixelArtPolicy.SceneSize(width, height, pixelScale);

        sceneWidth.Should().BeGreaterThanOrEqualTo(1, "a minimized window must not request a 0-wide render target");
        sceneHeight.Should().BeGreaterThanOrEqualTo(1);
    }

    [Fact]
    public void AutoPixelScale_ZeroHeight_IsStillAValidScale() => PixelArtPolicy.AutoScale(0).Should().Be(PixelArtPolicy.MinimumAutoScale);

    [Theory]
    [InlineData(12.37f, -5.02f, 1.95f, 3)]
    [InlineData(-400.6f, 311.9f, 0.75f, 2)]
    [InlineData(1003.333f, 77.7f, 4f, 6)]
    public void CameraSnap_PixelMode_TranslationIsMultipleOfPixel(float x, float y, float zoom, int pixelScale)
    {
        Vector2 snapped = PixelCameraSnap.SnapPosition(new Vector2(x, y), zoom, pixelScale);

        // The camera's screen-space translation (position × zoom, in full-resolution pixels) lands on the low-res grid.
        AssertWholeMultiple(snapped.X * zoom, pixelScale);
        AssertWholeMultiple(snapped.Y * zoom, pixelScale);

        // Snapping moves the camera by at most half a low-res pixel on each axis.
        MathF.Abs(snapped.X - x).Should().BeLessThanOrEqualTo((0.5f * pixelScale / zoom) + 1e-3f);
        MathF.Abs(snapped.Y - y).Should().BeLessThanOrEqualTo((0.5f * pixelScale / zoom) + 1e-3f);
    }

    [Theory]
    [InlineData(12.37f, -5.02f, 1.95f)]
    [InlineData(-400.6f, 311.9f, 0.75f)]
    public void CameraSnap_Off_TranslationUnchanged(float x, float y, float zoom)
    {
        Vector2 position = new(x, y);

        PixelCameraSnap.SnapPosition(position, zoom, pixelScale: 1).Should().Be(position);
        PixelArtPolicy.Resolve(enabled: false, choice: 3, windowHeight: 1080).Should().Be(1, "pixel mode off renders at full resolution");
    }

    [Fact]
    public void UiSettings_PixelArtMode_DefaultsTrue_AndRoundTrips()
    {
        new UiSettings().Display.PixelArtMode.Should().BeTrue("pixel art is on by default (ADR-051)");
        new UiSettings().Display.PixelScaleChoice.Should().BeNull("the scale is auto by default");

        string path = Path.Combine(Path.GetTempPath(), $"carbon-settings-{Guid.NewGuid():N}.ini");
        try
        {
            SettingsFiles.Write(path, s => (s.Display.PixelArtMode, s.Display.PixelScaleChoice) = (false, 4));

            string text = File.ReadAllText(path);
            text.Should().Contain("pixel_art = false");
            text.Should().Contain("pixel_scale = 4");

            UiSettings loaded = SettingsFiles.Load(path);
            loaded.Display.PixelArtMode.Should().BeFalse();
            loaded.Display.PixelScaleChoice.Should().Be(4);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void UiSettings_FileWithoutPixelKeys_LoadsDefaults()
    {
        string path = Path.Combine(Path.GetTempPath(), $"carbon-settings-{Guid.NewGuid():N}.ini");
        try
        {
            File.WriteAllText(path, "display.show_minimap = true\n");

            UiSettings loaded = SettingsFiles.Load(path);
            loaded.Display.PixelArtMode.Should().BeTrue();
            loaded.Display.PixelScaleChoice.Should().BeNull();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void UiSettings_UnknownPixelScale_FallsBackToAuto()
    {
        string path = Path.Combine(Path.GetTempPath(), $"carbon-settings-{Guid.NewGuid():N}.ini");
        try
        {
            File.WriteAllText(path, "display.pixel_scale = 7\n");

            SettingsFiles.Load(path).Display.PixelScaleChoice.Should().BeNull();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("auto", true, null)]
    [InlineData("2", true, 2)]
    [InlineData("3", true, 3)]
    [InlineData("4", true, 4)]
    [InlineData(" 4 ", true, 4)]
    [InlineData("5", false, null)]
    [InlineData("garbage", false, null)]
    [InlineData(null, false, null)]
    public void TryParseScale_ParsesKnownValues(string? text, bool ok, int? expected)
    {
        PixelArtPolicy.TryParseScale(text, out int? choice).Should().Be(ok);
        choice.Should().Be(expected);
    }

    [Fact]
    public void Resolve_Enabled_UsesAutoOrChoice()
    {
        PixelArtPolicy.Resolve(enabled: true, choice: null, windowHeight: 1080).Should().Be(PixelArtPolicy.AutoScale(1080));
        PixelArtPolicy.Resolve(enabled: true, choice: 4, windowHeight: 1080).Should().Be(4);
    }

    [Fact]
    public void NextPixelScaleChoice_CyclesAuto234()
    {
        int? choice = null;
        int?[] seen = new int?[4];
        for (int i = 0; i < seen.Length; i++)
        {
            choice = DisplaySettings.NextPixelScaleChoice(choice);
            seen[i] = choice;
        }

        seen.Should().Equal(2, 3, 4, null);
    }

    [Theory]
    [InlineData(3, 1.95f)]
    [InlineData(2, 0.75f)]
    [InlineData(6, 4f)]
    public void MinLineWidth_PixelMode_IsOneLowResPixelInWorldUnits(int pixelScale, float zoom) =>
        PixelArtPolicy.MinLineWorldWidth(pixelScale, zoom).Should().BeApproximately(pixelScale / zoom, 1e-6f);

    [Theory]
    [InlineData(1920, 1080, 3, 640, 360)]
    [InlineData(1366, 768, 2, 683, 384)]
    [InlineData(1280, 720, 1, 1280, 720)]
    public void SceneSize_DividesViewportByScale(int viewportWidth, int viewportHeight, int pixelScale, int width, int height) =>
        PixelArtPolicy.SceneSize(viewportWidth, viewportHeight, pixelScale).Should().Be((width, height));

    private static void AssertWholeMultiple(float value, int step)
    {
        float remainder = value - (MathF.Round(value / step) * step);
        MathF.Abs(remainder).Should().BeLessThan(1e-2f, $"{value} should be a multiple of {step}");
    }
}
