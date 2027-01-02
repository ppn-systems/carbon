// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Reveal;
using Carbon.App.Rendering.Cells;
using Carbon.App.Rendering.World.Underground;
using Carbon.App.VectorArt;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;

using FluentAssertions;

using NSubstitute;

using Silk.NET.OpenGL;

using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The film of the climb between the caverns and the underworld: when it runs and what it leaves uncovered.</summary>
[Collection("GameText")]
public sealed class DeepClimbTests
{
    [Theory]
    [InlineData("caverns", "underworld", true, true)]
    [InlineData("underworld", "caverns", true, false)]
    [InlineData("overworld", "caverns", false, false)]
    [InlineData("underworld", "skyhaven", false, false)]
    public void AChangeOfWorld_StartsAFilm_OnlyForTheClimb(string from, string to, bool runs, bool down)
    {
        IWorldReadModel world = At(from);
        DeepClimb climb = new();
        climb.Watch(world, shown: true);

        world.WorldId.Returns(to);
        climb.Watch(world, shown: true);

        climb.IsRunning.Should().Be(runs);
        climb.Down.Should().Be(down);
    }

    [Fact]
    public void AFirstSight_OfTheUnderworld_IsNoClimb()
    {
        DeepClimb climb = new();

        climb.Watch(At("underworld"), shown: true);

        climb.IsRunning.Should().BeFalse();
    }

    [Fact]
    public void AFilm_StepsAtMostAFifteenthOfASecond_AndEnds()
    {
        IWorldReadModel world = At("caverns");
        DeepClimb climb = new();
        climb.Watch(world, shown: true);
        world.WorldId.Returns("underworld");
        climb.Watch(world, shown: true);

        climb.Step(2f, reduceMotion: false);
        climb.Elapsed.Should().BeApproximately(1f / 15f, 0.0001f);
        climb.IsRunning.Should().BeTrue();

        for (int i = 0; i < 30; i++)
        {
            climb.Step(1f / 15f, reduceMotion: false);
        }

        climb.IsRunning.Should().BeFalse();
    }

    [Fact]
    public void AFilm_AtTwoFramesASecond_EndsAfterThreeSecondsShown()
    {
        IWorldReadModel world = At("caverns");
        DeepClimb climb = new();
        climb.Watch(world, shown: true);
        world.WorldId.Returns("underworld");
        climb.Watch(world, shown: true);

        // A first frame long enough to build a world counts for none of it.
        climb.Step(5f, reduceMotion: false);
        for (int i = 0; i < 5; i++)
        {
            climb.Step(0.5f, reduceMotion: false);
        }

        climb.IsRunning.Should().BeTrue();
        climb.Step(0.5f, reduceMotion: false);
        climb.IsRunning.Should().BeFalse();
    }

    [Fact]
    public void WithReduceMotion_TheFade_EndsAfterItsOwnShortTime()
    {
        IWorldReadModel world = At("caverns");
        DeepClimb climb = new();
        climb.Watch(world, shown: true);
        world.WorldId.Returns("underworld");
        climb.Watch(world, shown: true);

        for (int i = 0; i < 7; i++)
        {
            climb.Step(1f / 15f, reduceMotion: true);
        }

        climb.IsRunning.Should().BeTrue();
        climb.Step(1f / 15f, reduceMotion: true);
        climb.IsRunning.Should().BeFalse();

        CellGrid grid = CellGrid.For(1280, 720);
        Centre done = new(grid);
        DeepClimbFilm.Paint(done, in grid, DeepClimbFilm.StillDuration, down: true, reduceMotion: true);
        done.Alpha.Should().Be(0, "the fade has cleared");
    }

    [Fact]
    public void ARunningReveal_WaitsBehindTheFilm_AndGoesOnAfterIt()
    {
        StillWorld world = new() { WorldId = "caverns" };
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using HudOverlay hud = new(
            ShownWorldSession.Over(world), device, new HudStores(string.Empty, TestMachine.Resources), VectorArtLibrary.LoadOrDefault(TestMachine.Resources));
        hud.Reveal.Open(7, "source", [new RevealPrize(10, 1)], []);
        hud.Stepper.Update(world, 1280, 720, 0.1f);
        float seen = hud.Reveal.Show.Elapsed;

        world.WorldId = "underworld";
        hud.Stepper.Update(world, 1280, 720, 0.1f);
        hud.Reveal.Escape();
        hud.Stepper.Update(world, 1280, 720, 0.1f);

        hud.Reveal.Show.Elapsed.Should().Be(seen, "its clock stands behind the film");
        hud.Reveal.IsRolling.Should().BeTrue("a press behind the film does nothing to it");

        for (int i = 0; i < 30; i++)
        {
            hud.Climb.Step(0.1f, reduceMotion: false);
        }

        hud.Stepper.Update(world, 1280, 720, 0.1f);

        hud.Reveal.Show.Elapsed.Should().BeGreaterThan(seen);
    }

    [Fact]
    public void AHiddenHud_EndsTheFilm()
    {
        IWorldReadModel world = At("caverns");
        DeepClimb climb = new();
        climb.Watch(world, shown: true);
        world.WorldId.Returns("underworld");
        climb.Watch(world, shown: true);

        climb.Watch(world, shown: false);

        climb.IsRunning.Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheView_IsCoveredAtFirst_AndOpensOnTheHeroAtTheEnd(bool down)
    {
        CellGrid grid = CellGrid.For(1280, 720);

        Centre early = new(grid);
        DeepClimbFilm.Paint(early, in grid, 0.1f, down, reduceMotion: false);
        Centre late = new(grid);
        DeepClimbFilm.Paint(late, in grid, DeepClimbFilm.Duration - 0.05f, down, reduceMotion: false);

        early.Covered.Should().BeTrue();
        late.Covered.Should().BeFalse();
    }

    private static IWorldReadModel At(string worldId)
    {
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.WorldId.Returns(worldId);
        world.IsReady.Returns(true);
        return world;
    }

    // Whether anything was painted over the middle cell, where the hero stands.
    private sealed class Centre(CellGrid grid) : ICellCanvas
    {
        public bool Covered { get; private set; }

        public byte Alpha { get; private set; }

        public void Fill(int x, int y, int width, int height, ColorRgba color)
        {
            int cx = grid.Columns / 2;
            int cy = grid.Rows / 2;
            this.Alpha = Math.Max(this.Alpha, color.A);
            this.Covered |= width > 0 && height > 0 && x <= cx && cx < x + width && y <= cy && cy < y + height;
        }
    }
}
