// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Desktop.Rendering.World.Flight;
using Carbon.Desktop.Rendering.World.Flight.Balloon;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Batching.Vertices;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 384: the hero in the basket stands clear of the burner (docs/art/look.md, "The balloon and the flight").</summary>
public sealed class BalloonPassengerTests
{
    // The burner's brass plate is two rows with its dark foot under them.
    private const int PlateFoot = 2;

    // The ropes a helmeted head needs between skirt and rim.
    private const int RopeRows = 28;

    // Sky that must show between the burner and the head.
    private const int Air = 3;

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void The_head_of_a_passenger_in_a_helmet_stays_below_the_burner(int look)
    {
        _ = CharacterLookResolver.TryResolve(HeroArt.Library, new StillWorld().Races.Current, default, out CompiledVectorRig? rig, out CharacterPalette palette);
        FlightPassenger passenger = new();
        passenger.Board(HeroArt.Library, rig!, palette, new VisualEquipmentLoadout(17, 18, 19, 20));
        using HeadlessGeometry geometry = new();

        passenger.Draw(geometry.Batch, 0, 0, 0.4f, look, burning: false);

        float top = float.MaxValue;
        foreach (VertexColor vertex in geometry.Vertices)
        {
            top = Math.Min(top, vertex.Position.Y);
        }

        top.Should().BeGreaterThan(BurnerPlateRow() + PlateFoot + Air, "the flame must not sit on the head");
    }

    [Fact]
    public void The_ropes_hold_the_burner_high_over_the_basket()
    {
        BalloonShape.Back.Where(run => run.Material == BalloonMaterial.Rope).Select(run => run.Y).Distinct()
            .Should().HaveCountGreaterThanOrEqualTo(RopeRows);
        BurnerPlateRow().Should().BeLessThan(BalloonShape.RimRow - (RopeRows - 8), "the flame stands clear of the basket");
    }

    // The lowest brass row of the burner as the balloon draws it, between its skirt and its basket.
    private static int BurnerPlateRow() => BalloonShape.Back
        .Where(run => run.Material == BalloonMaterial.Brass && run.Y > BalloonShape.SkirtRow + 3 && run.Y < BalloonShape.RimRow - 3)
        .Max(run => (int)run.Y);
}
