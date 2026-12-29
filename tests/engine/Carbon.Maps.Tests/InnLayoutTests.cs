// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The furnishing of an inn leaves a free way from the step to everything a guest goes to (ADR-212 D2).</summary>
public sealed class InnLayoutTests
{
    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 3)]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    public void Ways_ToTheDoorEveryBedTheCounterAndTheHearth_AreFree(byte variant, int beds)
    {
        VillageBuildingTemplate inn = InnLayouts.Of(variant);
        Dictionary<(int X, int Y), StructureKind> taken = [];
        List<(int X, int Y, StructureKind Kind)> pieces = [];
        foreach (VillageFurniture piece in inn.Furniture)
        {
            TestStructures.Shipped.TryGet(piece.Type, out StructureDefinition definition).Should().BeTrue();
            (int width, int height) = definition.GetFootprint(StructureRotation.North);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    pieces.Add((piece.X + x, piece.Y + y, piece.Type));
                    if (definition.Passability != StructurePassability.Standable)
                    {
                        taken.Add((piece.X + x, piece.Y + y), piece.Type);
                    }
                }
            }
        }

        HashSet<(int X, int Y)> walked = Walk(inn, taken, (InnLayouts.DoorX, InnLayouts.DoorstepY));

        walked.Should().Contain((InnLayouts.DoorX, InnLayouts.DoorstepY - 1), "the door is passed");
        walked.Should().Contain((InnLayouts.DoorX, InnLayouts.DoorstepY - 2));
        List<(int X, int Y)> foot =
        [
            .. pieces.Where(piece => piece.Kind == StructureKind.WoodBed).GroupBy(piece => piece.X)
                .Select(bed => (bed.Key, bed.Max(piece => piece.Y) + 1)),
        ];
        foot.Should().HaveCount(beds);
        walked.Should().Contain(foot, "a sleeper comes to the foot of each bed");
        foreach ((int x, int y, _) in pieces.Where(piece => piece is { Kind: StructureKind.WoodTable, Y: 3 }))
        {
            walked.Should().Contain((x, y + 1), "a guest stands before the counter");
        }

        (int hx, int hy, _) = pieces.Single(piece => piece.Kind == StructureKind.Fireplace);
        walked.Should().Contain((hx, hy - 1));
    }

    private static HashSet<(int X, int Y)> Walk(
        VillageBuildingTemplate inn, Dictionary<(int X, int Y), StructureKind> taken, (int X, int Y) from)
    {
        HashSet<(int X, int Y)> walked = [from];
        Queue<(int X, int Y)> open = new([from]);
        while (open.TryDequeue(out (int X, int Y) at))
        {
            foreach ((int X, int Y) next in new[] { (at.X + 1, at.Y), (at.X - 1, at.Y), (at.X, at.Y + 1), (at.X, at.Y - 1) })
            {
                if (next.X >= 0 && next.X < inn.Width && next.Y >= 0 && next.Y < inn.Height &&
                    inn.CellAt(next.X, next.Y) != VillageBuildingTemplate.WallCell && !taken.ContainsKey(next) && walked.Add(next))
                {
                    open.Enqueue(next);
                }
            }
        }

        return walked;
    }
}
