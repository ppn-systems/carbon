// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Hud;
using Carbon.Desktop.Rendering.PostProcessing;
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
        new UiSettings().PixelArtMode.Should().BeTrue("pixel art is on by default (ADR-051)");
        new UiSettings().PixelScaleChoice.Should().BeNull("the scale is auto by default");

        string path = Path.Combine(Path.GetTempPath(), $"carbon-settings-{Guid.NewGuid():N}.ini");
        try
        {
            new UiSettings { PixelArtMode = false, PixelScaleChoice = 4 }.Save(path);

            string text = File.ReadAllText(path);
            text.Should().Contain("pixel_art = false");
            text.Should().Contain("pixel_scale = 4");

            UiSettings loaded = UiSettings.LoadOrDefault(path);
            loaded.PixelArtMode.Should().BeFalse();
            loaded.PixelScaleChoice.Should().Be(4);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(3, 1.95f)]
    [InlineData(2, 0.75f)]
    [InlineData(6, 4f)]
    public void MinLineWidth_PixelMode_IsOneLowResPixelInWorldUnits(int pixelScale, float zoom) =>
        PixelArtPolicy.MinLineWorldWidth(pixelScale, zoom).Should().BeApproximately(pixelScale / zoom, 1e-6f);

    [Fact]
    public void PixelLineFloor_RaisesThinStrokesOnlyWhileActive()
    {
        float thin = 0.2f;
        PixelLineFloor.Clamp(thin).Should().Be(thin, "no floor outside the world pass");

        using (PixelLineFloor.Enter(1.5f))
        {
            PixelLineFloor.Clamp(thin).Should().Be(1.5f, "thin strokes rise to one low-res pixel");
            PixelLineFloor.Clamp(2f).Should().Be(2f, "thick strokes are untouched");
        }

        PixelLineFloor.Clamp(thin).Should().Be(thin, "the floor is restored on dispose");
    }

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
