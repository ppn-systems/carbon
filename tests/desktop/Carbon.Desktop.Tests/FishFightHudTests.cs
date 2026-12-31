// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Gameplay.Input.HudPresses;
using Carbon.Desktop.Gameplay.Input.WorldPresses;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.Overlays.LootAndFishing;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Simulation.Fishing;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The contest on screen and what a press does in it (ADR-208 D9).</summary>
public sealed class FishFightHudTests
{
    private static readonly FishFightSetup s_setup = new()
    {
        ZoneSize = 3000,
        MarkStart = 1500,
        GaugeStart = 3000,
        Fill = 56,
        Drain = 56,
        GraceSteps = 30,
        MaxSteps = 1200,
        Rise = 56,
        Fall = 44,
        TopSpeed = 400,
        Bounce = 350,
        Moves = default,
    };

    private static FishFightView Running()
    {
        FishFightState state = FishFightRule.Start(s_setup);
        return new FishFightView(s_setup, state, state, 1f);
    }

    [Theory]
    [InlineData(800, 600)]
    [InlineData(1280, 720)]
    [InlineData(1600, 900)]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1440)]
    [InlineData(1024, 1400)]
    public void Layout_AtEveryScale_StandsInTheWindowAboveTheBarsAndAwayFromTheWater(int width, int height)
    {
        using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory()!).Faces(GameText.Current.Locales[0]), 1f);
        StillWorld world = new();
        CameraRig2D camera = new(new Camera2D(width, height), false);
        camera.SnapTo(world.LocalPlayerInterpolatedPosition);
        OverlayScale scale = new(UiScale.Fit(width, height));
        int heroTile = (int)(world.LocalPlayerInterpolatedPosition.X / world.ChunkWorld.TileSize);
        float hero = camera.Camera.WorldToScreen(world.LocalPlayerInterpolatedPosition).X;
        world.LocalFight = Running();
        FishFightRenderer renderer = new();

        foreach (int water in new[] { -4, 4 })
        {
            world.LocalFishing = new FishingView(FishingPhase.Fighting, heroTile + water, 0);
            renderer.Layout(world, camera, font, scale, width, height);

            renderer.Box.Width.Should().BePositive();
            renderer.Box.X.Should().BeGreaterThanOrEqualTo(0f);
            renderer.Box.Y.Should().BeGreaterThanOrEqualTo(0f);
            renderer.Box.Right.Should().BeLessThanOrEqualTo(width);
            renderer.Box.Bottom.Should().BeLessThanOrEqualTo(height - scale.Round(150f), "the bars at the bottom stay clear");
            (water > 0 ? renderer.Box.Right < hero : renderer.Box.X > hero).Should().BeTrue("the track leaves the water in view");
        }

        world.LocalFight = default;
        renderer.Layout(world, camera, font, scale, width, height);
        renderer.Box.Should().Be(default(RectangleF));
    }

    [Fact]
    public void LayoutAndDraw_OfARunningContest_AllocateNothing()
    {
        using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory()!).Faces(GameText.Current.Locales[0]), 1f);
        using HeadlessGeometry geometry = new(2f);
        StillWorld world = new() { LocalFight = Running() };
        CameraRig2D camera = new(new Camera2D(1280, 720), false);
        camera.SnapTo(world.LocalPlayerInterpolatedPosition);
        FishFightRenderer renderer = new();

        AllocationResult window = AllocationProbe.Measure(300, warmupIterations: 300, _ =>
        {
            geometry.Clear();
            renderer.Layout(world, camera, font, OverlayScale.One, 1280, 720);
            renderer.DrawGeometry(geometry.Batch);
        });

        window.Bytes.Should().Be(0, $"a frame of a contest allocates nothing ({window})");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task APress_IsTakenByTheContestAndOnlyByIt(bool fighting)
    {
        StillWorld world = new() { LocalFight = fighting ? Running() : default };
        SubstituteWorldSession session = new();
        await using System.Runtime.CompilerServices.ConfiguredAsyncDisposable lease = session.ConfigureAwait(false);
        session.Inner.Fishing.Returns(world.Fishing);
        WorldPress press = default;

        new FishFightPress(session.Fishing).TryHandle(in press).Should().Be(fighting);
    }
}
