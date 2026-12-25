// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Generators;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A death is a moment: the fall is seen first, then a window below the body.</summary>
public sealed class DeathMomentTests
{
    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1280, 800)]
    [InlineData(1920, 1080)]
    public void The_window_of_death_does_not_cover_the_body(int width, int height)
    {
        float tile = WorldGenerationConfig.DefaultTileSize * CameraRig2D.RestingZoom;
        // The body and the gold that fell from it: the middle tile and a half around the hero.
        RectangleF body = new((width * 0.5f) - tile, (height * 0.5f) - tile, tile * 2f, tile * 1.6f);

        RectangleF tallest = DeathWindowLayout.Panel(width, height, notes: 2);

        tallest.Y.Should().BeGreaterThan(body.Bottom);
        tallest.Bottom.Should().BeLessThan(height - 80, "it stands above the hotbar");
        DeathScreenWidget.GetRespawnButtonRect(width, height).Bottom.Should().BeLessThan(tallest.Bottom);
        DeathScreenWidget.GetRespawnButtonRect(width, height).Y.Should().BeGreaterThan(tallest.Y);
    }

    [Fact]
    public void The_window_waits_for_the_fall()
    {
        DeathMotion motion = new();
        motion.Step(0f, down: true);

        motion.Step(DeathMotion.FallSeconds * 0.5f, down: true);
        motion.VeilOpacity.Should().BeApproximately(0.5f, 0.001f);
        motion.IsWindowShown.Should().BeFalse();
        motion.WindowOpacity.Should().Be(0f);

        motion.Step(DeathMotion.FallSeconds * 0.5f, down: true);
        motion.VeilOpacity.Should().Be(1f);
        motion.IsWindowShown.Should().BeTrue();
        motion.IsWindowStanding.Should().BeFalse("the window still comes in from below");
        motion.WindowOffsetY.Should().Be(DeathMotion.RisePixels);

        motion.Step(DeathMotion.RiseSeconds, down: true);
        motion.IsWindowStanding.Should().BeTrue();
        motion.WindowOpacity.Should().Be(1f);
        motion.WindowOffsetY.Should().Be(0f);
    }

    [Fact]
    public void A_later_death_starts_over()
    {
        DeathMotion motion = new();
        motion.Step(0f, down: true);
        motion.Step(2f, down: true);

        motion.Step(0.016f, down: false);

        motion.VeilOpacity.Should().Be(0f);
        motion.IsWindowShown.Should().BeFalse();
    }

    [Fact]
    public void With_reduced_motion_the_window_only_fades()
    {
        DeathMotion motion = new() { ReduceMotion = true };
        motion.Step(0f, down: true);

        motion.Step(DeathMotion.FallSeconds + (DeathMotion.RiseSeconds * 0.5f), down: true);

        motion.WindowOffsetY.Should().Be(0f);
        motion.WindowOpacity.Should().BeInRange(0.01f, 0.99f);
    }
}
