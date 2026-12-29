// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Flight;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Batching.Vertices;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 384: the hero in the basket stands clear of the burner (docs/art/look.md, "The balloon and the flight").</summary>
public sealed class BalloonPassengerTests
{
    // The burner's plate takes this many rows from its mouth down.
    private const int BurnerRows = 3;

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

        top.Should().BeGreaterThan(BalloonShape.BurnerRow + BurnerRows + Air, "the flame must not sit on the head");
    }
}
