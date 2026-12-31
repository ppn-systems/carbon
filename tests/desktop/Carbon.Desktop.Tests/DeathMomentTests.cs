// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Elements.Bars;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Maps.Generators;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Silk.NET.OpenGL;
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
        DeathWindowLayout.Respawn(width, height).Bottom.Should().BeLessThan(tallest.Bottom);
        DeathWindowLayout.Respawn(width, height).Y.Should().BeGreaterThan(tallest.Y);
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

    [Theory]
    [InlineData(0.75f)]
    [InlineData(2.4f)]
    [InlineData(4f)]
    public void The_clearing_is_sized_for_the_zoom_in_use(float zoom)
    {
        using GeometryCapture capture = new();
        using UiScaleState scale = new(() => null);
        using HudResourceSet resources = new(Substitute.For<IGraphicsDevice>(), scale, ownsUi: false);
        HudSurface surface = new(new HudUiState(), PlayerFiles.InMemory(), resources);
        surface.Death.Step(0f, down: true);
        surface.Death.Step(DeathMotion.FallSeconds, down: true);
        DeathVeilElement veil = new(surface);
        HudFrame frame = new(Substitute.For<IWorldReadModel>(), null!, capture.Batch, null!, null, 0f, 1280, 720, null, null, CameraZoom: zoom);

        float clear = capture.Draw(_ => veil.DrawGeometry(frame))
            .Where(v => (v.Color >> 24) == 0)
            .Max(v => MathF.Abs(v.Position.X - 640f));

        clear.Should().BeApproximately(DeathVeil.ClearTilesWide * WorldGenerationConfig.DefaultTileSize * zoom * 0.5f, 0.5f);
    }

    [Fact]
    public void A_rift_wait_is_not_drawn_over_an_open_window()
    {
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using SpriteBatch sprites = new(device);
        using HudOverlayRenderer hud = new(QuietWorld.Session(), device, new HudStores(string.Empty), VectorArtLibrary.LoadOrDefault());
        StillWorld world = new() { RiftState = new RiftView { Phase = RiftPhase.Run } };
        hud.State.Windows.Open(hud.PlayerWindow);

        long Draws()
        {
            for (int frame = 0; frame < 120; frame++)
            {
                hud.Stepper.Update(world, 1280, 720, 1f / 60f);
                hud.Painter.Render(world, sprites, 1280, 720, 1f / 60f);
            }

            long before = device.DrawCallCount;
            hud.Painter.Render(world, sprites, 1280, 720, 1f / 60f);
            return device.DrawCallCount - before;
        }

        long alive = Draws();
        world.RiftState = new RiftView { Phase = RiftPhase.Run, RespawnSeconds = 8 };

        Draws().Should().Be(alive, "the window stays on top and takes the clicks");
        hud.State.Windows.Close(hud.PlayerWindow);
        hud.State.Windows.Transition.ReduceMotion = true;
        long open = Draws();
        world.RiftState = new RiftView { Phase = RiftPhase.Run };
        open.Should().BeGreaterThan(Draws(), "with no window the wait is shown");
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
