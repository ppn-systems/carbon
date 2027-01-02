// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Composition;
using Carbon.App.Rendering.Cells;
using Carbon.App.Rendering.World.Underground;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;

using FluentAssertions;

using NSubstitute;

using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The film of the climb between the caverns and the underworld: when it runs and what it leaves uncovered.</summary>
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

        public void Fill(int x, int y, int width, int height, ColorRgba color)
        {
            int cx = grid.Columns / 2;
            int cy = grid.Rows / 2;
            this.Covered |= width > 0 && height > 0 && x <= cx && cx < x + width && y <= cy && cy < y + height;
        }
    }
}
