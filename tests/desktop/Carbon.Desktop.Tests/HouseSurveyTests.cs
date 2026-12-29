// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

// When the houses in view are surveyed again. A survey is seen by emptying its result first: only a survey fills it again.
public sealed class HouseSurveyTests
{
    private const float Tile = 32f;
    private const ulong Seed = 1337UL;

    private readonly ChunkWorld2D _world = new(new ProceduralWorldGenerator(Seed));
    private readonly Houses _houses = new(Tile, new ProceduralWorldGenerator(Seed));
    private readonly ViewBounds _view = new(0f, 0f, 30f * Tile, 20f * Tile);

    public HouseSurveyTests()
    {
        Box(_world.Buildings, 8, 8, 14, 14);
        Box(_world.Buildings, 36, 8, 40, 14); // stays whatever happens to the first, and lies in the next chunk
        _world.Buildings.SetNoRoof(22, 22, noRoof: true);
        _world.Buildings.ForcePlaceStructure(20, 10, StructureKind.Furnace);
        _houses.Survey.Refresh(_world.Buildings, in _view);
        _houses.InView.RoomCount.Should().Be(2);
    }

    public static TheoryData<string> Read =>
    [
        "wall built", "wall demolished", "wall destroyed", "door demolished", "furniture placed", "other kind",
        "marked open", "mark cleared", "delta of pieces", "delta of marks",
    ];

    public static TheoryData<string> NotRead =>
    [
        "door opened", "door sent again", "wall damaged", "wall repaired", "furnace lit", "wall far away", "mark far away",
    ];

    [Theory]
    [MemberData(nameof(Read))]
    public void Refresh_AChangeOfWhatItReadsInTheArea_SurveysAgain(string change)
    {
        this.Apply(change);

        this.Surveys().Should().BeTrue();
        this.Picture().Should().Be(this.FreshPicture(), "a kept survey must not differ from a new one");
    }

    [Theory]
    [MemberData(nameof(NotRead))]
    public void Refresh_AChangeItDoesNotRead_KeepsTheSurvey(string change)
    {
        if (change == "wall repaired")
        {
            _world.Buildings.ApplyDamage(8, 10, 1f, out _);
            _houses.Survey.Refresh(_world.Buildings, in _view);
        }

        string before = this.Picture();
        this.Apply(change);

        this.Surveys().Should().BeFalse();
        this.FreshPicture().Should().Be(before, "what was kept is still right");
    }

    // The room is walked from the walls in the area to its far end, which lies well outside it.
    [Fact]
    public void Refresh_AWallOfARoomThatRunsOutOfTheAreaFalls_SurveysAgain()
    {
        Box(_world.Buildings, 4, 25, 130, 27);
        _houses.Survey.Refresh(_world.Buildings, in _view);
        _houses.InView.RoomCount.Should().Be(3);

        _world.Buildings.TryDemolishStructure(130, 26).Should().BeTrue();
        _houses.Survey.Refresh(_world.Buildings, in _view);

        _houses.InView.RoomCount.Should().Be(2);
    }

    // A walk past the first survey's area is read too when nothing in the area itself changed since.
    [Fact]
    public void Refresh_TheViewLeavesTheArea_SurveysAgain()
    {
        ViewBounds east = new(40f * Tile, 0f, 70f * Tile, 20f * Tile);
        _houses.InView.Clear();

        _houses.Survey.Refresh(_world.Buildings, in east);

        _houses.InView.RoomCount.Should().BePositive();
    }

    private bool Surveys()
    {
        _houses.InView.Clear();
        _houses.Survey.Refresh(_world.Buildings, in _view);
        return _houses.InView.RoomCount > 0;
    }

    private void Apply(string change)
    {
        BuildingGrid grid = _world.Buildings;
        switch (change)
        {
            case "wall built":
                grid.ForcePlaceStructure(11, 11, StructureKind.WoodWall);
                break;
            case "wall demolished":
                grid.TryDemolishStructure(8, 10).Should().BeTrue();
                break;
            case "wall destroyed":
                grid.ApplyDamage(8, 10, 1_000_000f, out _).Should().BeTrue();
                break;
            case "door demolished":
                grid.TryDemolishStructure(11, 14).Should().BeTrue();
                break;
            case "furniture placed":
                grid.ForcePlaceStructure(10, 10, StructureKind.WoodBed);
                break;
            case "other kind":
                grid.ForcePlaceStructure(8, 8, StructureKind.StoneWall);
                break;
            case "marked open":
                grid.SetNoRoof(10, 10, noRoof: true).Should().BeTrue();
                break;
            case "mark cleared":
                grid.SetNoRoof(22, 22, noRoof: false).Should().BeTrue();
                break;
            case "delta of pieces": // the chunk now holds one wall and no house
                ChunkDelta pieces = new(0, 0);
                grid.TryGetStructure(8, 8, out StructureTile wall).Should().BeTrue();
                pieces.Buildings.SetStructure(10, 10, in wall);
                _world.ImportDelta(pieces).Should().BeTrue();
                break;
            case "delta of marks":
                ChunkDelta marks = new(0, 0);
                foreach ((int x, int y) in grid.PlacedStructures.Select(p => p.Key).Where(k => k.X < 32).ToArray())
                {
                    grid.TryGetStructure(x, y, out StructureTile standing);
                    marks.Buildings.SetStructure(x, y, in standing);
                }

                marks.Buildings.SetNoRoof(10, 10, noRoof: true);
                _world.ImportDelta(marks).Should().BeTrue();
                break;
            case "door opened":
                grid.SetDoorState(11, 14, DoorState.Open, out _).Should().BeTrue();
                break;
            case "door sent again": // as the client takes the server's news of a door
                grid.ForcePlaceStructure(11, 14, StructureKind.WoodDoor);
                grid.SetDoorState(11, 14, DoorState.Open, out _).Should().BeTrue();
                break;
            case "wall damaged":
                grid.ApplyDamage(8, 10, 1f, out _).Should().BeTrue();
                break;
            case "wall repaired":
                grid.RepairStructure(8, 10, 1f, out _).Should().BeTrue();
                break;
            case "furnace lit":
                grid.SetFurnaceLit(20, 10, lit: true, out _).Should().BeTrue();
                break;
            case "wall far away":
                grid.ForcePlaceStructure(2000, 10, StructureKind.WoodWall);
                break;
            case "mark far away":
                grid.SetNoRoof(2000, 10, noRoof: true).Should().BeTrue();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(change), change, "No such change.");
        }
    }

    private string Picture() => Picture(_houses.InView);

    private string FreshPicture()
    {
        Houses fresh = new(Tile, new ProceduralWorldGenerator(Seed));
        fresh.Survey.Refresh(_world.Buildings, in _view);
        return Picture(fresh.InView);
    }

    private static string Picture(HousesInView houses) => string.Join(
        '|',
        Enumerable.Range(0, houses.RoomCount).Select(i => $"{houses.Room(i) with { TileStart = 0 }} in {houses.BuildingOf(i)}"));

    // A closed rectangle of wooden wall with a door in the middle of its south side.
    private static void Box(BuildingGrid grid, int left, int top, int right, int bottom)
    {
        for (int y = top; y <= bottom; y++)
        {
            for (int x = left; x <= right; x++)
            {
                if (x == left || x == right || y == top || y == bottom)
                {
                    grid.ForcePlaceStructure(x, y, y == bottom && x == (left + right) / 2 ? StructureKind.WoodDoor : StructureKind.WoodWall);
                }
            }
        }
    }
}
