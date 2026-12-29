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
        List<(int X, int Y, StructureKind Kind)> counter = [.. pieces.Where(piece => piece.Kind == StructureKind.InnCounter)];
        counter.Should().NotBeEmpty();
        foreach ((int x, int y, _) in counter)
        {
            walked.Should().Contain((x, y + 1), "a guest stands before the counter");
        }

        (int hx, int hy, _) = pieces.Single(piece => piece.Kind == StructureKind.Fireplace);
        walked.Should().Contain((hx, hy - 1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Room_HasNoPieceOnAnotherOrOnTheKeeper_AndNoDecorationTwice(byte variant)
    {
        VillageBuildingTemplate inn = InnLayouts.Of(variant);
        (int X, int Y) keeper = inn.NpcSpot!.Value;
        HashSet<(int X, int Y)> covered = [];
        List<StructureKind> inside = [];
        foreach (VillageFurniture piece in inn.Furniture)
        {
            TestStructures.Shipped.TryGet(piece.Type, out StructureDefinition definition).Should().BeTrue();
            (int width, int height) = definition.GetFootprint(StructureRotation.North);
            for (int y = piece.Y; y < piece.Y + height; y++)
            {
                for (int x = piece.X; x < piece.X + width; x++)
                {
                    covered.Add((x, y)).Should().BeTrue($"{piece.Type} shares tile {x},{y}");
                }
            }

            if (piece.Y < InnLayouts.DoorstepY - 1)
            {
                inside.Add(piece.Type);
            }
        }

        // The keeper's sprite stands up into the tile behind, and a step to either side stays free.
        foreach ((int x, int y) in new[] { keeper, (keeper.X, keeper.Y - 1), (keeper.X - 1, keeper.Y), (keeper.X + 1, keeper.Y) })
        {
            covered.Should().NotContain((x, y));
        }

        inside.Where(kind => kind is not (StructureKind.WoodBed or StructureKind.Bench or StructureKind.Chair))
            .Should().OnlyHaveUniqueItems();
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
