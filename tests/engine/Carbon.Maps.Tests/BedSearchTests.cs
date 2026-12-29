// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Beds;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The one rule of which bed a player would lie in (ADR-206 D1, D3).</summary>
public sealed class BedSearchTests
{
    private const float Tile = 32f;
    private const float Reach = 1.6f;

    [Theory]
    [InlineData(10, -0.01f, true)]
    [InlineData(10, 0.01f, false)]
    [InlineData(11, -0.01f, true)]
    [InlineData(11, 0.01f, false)]
    public void Find_ToTheLastTileOfReach_CountsEitherTileOfTheBed(int bedTileY, float beyond, bool found)
    {
        // A bed standing on the tiles (10, 10) and (10, 11): each end is asked for from its own side.
        Beds beds = new();
        beds.Put(10, 10, StructureRotation.North);
        float side = bedTileY == 10 ? -1f : 1f;
        Vector2 position = new(10.5f * Tile, (bedTileY + 0.5f + (side * (Reach + beyond))) * Tile);

        BedChoice choice = beds.Find(position);

        choice.Kind.Should().Be(found ? BedChoiceKind.Free : BedChoiceKind.None);
    }

    [Theory]
    [InlineData(StructureRotation.North)]
    [InlineData(StructureRotation.East)]
    [InlineData(StructureRotation.South)]
    [InlineData(StructureRotation.West)]
    public void TryGet_TheFarTile_GivesTheAnchorAndTheFacingOfTheBed(StructureRotation rotation)
    {
        Beds beds = new();
        beds.Put(20, 30, rotation);
        bool sideways = rotation is StructureRotation.East or StructureRotation.West;

        BedSearch.TryGet(beds.Grid, beds.Records, sideways ? 21 : 20, sideways ? 30 : 31, out BedPlace bed).Should().BeTrue();

        bed.Should().Be(new BedPlace(20, 30, rotation));
        (bed.Width, bed.Height).Should().Be(sideways ? (2, 1) : (1, 2));
    }

    [Fact]
    public void Find_TwoFreeBeds_PicksTheClosest()
    {
        Beds beds = new();
        beds.Put(11, 10, StructureRotation.North);
        beds.Put(9, 10, StructureRotation.North);

        BedChoice choice = beds.Find(new Vector2(10.7f * Tile, 10.5f * Tile));

        choice.Should().Be(new BedChoice(BedChoiceKind.Free, new BedPlace(11, 10, StructureRotation.North)));
    }

    [Fact]
    public void Find_TheClosestIsTaken_PassesItOverForAFreeOne()
    {
        Beds beds = new();
        beds.Put(11, 10, StructureRotation.North);
        beds.Put(9, 10, StructureRotation.North);
        beds.Taken.Add(new BedPlace(11, 10, StructureRotation.North));

        BedChoice choice = beds.Find(new Vector2(10.7f * Tile, 10.5f * Tile));

        choice.Should().Be(new BedChoice(BedChoiceKind.Free, new BedPlace(9, 10, StructureRotation.North)));
    }

    [Fact]
    public void Find_OnlyATakenBedInReach_NamesItAsTaken()
    {
        Beds beds = new();
        beds.Put(11, 10, StructureRotation.North);
        beds.Taken.Add(new BedPlace(11, 10, StructureRotation.North));

        BedChoice choice = beds.Find(new Vector2(10.5f * Tile, 10.5f * Tile));

        choice.Should().Be(new BedChoice(BedChoiceKind.Taken, new BedPlace(11, 10, StructureRotation.North)));
    }

    [Fact]
    public void Find_NoBedOrARuinedOne_FindsNothing()
    {
        Beds beds = new();
        Vector2 position = new(10.5f * Tile, 10.5f * Tile);
        beds.Find(position).Kind.Should().Be(BedChoiceKind.None);
        beds.Grid.ForcePlaceStructure(11, 10, StructureKind.WoodChest);

        beds.Find(position).Kind.Should().Be(BedChoiceKind.None);
    }

    private sealed class Beds
    {
        public BuildingGrid Grid { get; } = new(TestStructures.Shipped, PieceListeners.None);

        public RecordBook Records { get; } = new();

        public HashSet<BedPlace> Taken { get; } = [];

        public void Put(int anchorX, int anchorY, StructureRotation rotation)
        {
            bool sideways = rotation is StructureRotation.East or StructureRotation.West;
            for (int part = 0; part < 2; part++)
            {
                (int dx, int dy) = sideways ? (part, 0) : (0, part);
                this.Grid.ForcePlaceStructure(anchorX + dx, anchorY + dy, StructureKind.WoodBed);
                this.Records.SetRecord(anchorX + dx, anchorY + dy, new StructureRecord(0, (byte)dx, (byte)dy, rotation, StructureKind.None));
            }
        }

        public BedChoice Find(Vector2 position) =>
            BedSearch.Find(this.Grid, this.Records, position, Tile, Reach, new Occupancy(this.Taken));
    }

    private readonly struct Occupancy(HashSet<BedPlace> taken) : IBedOccupancy
    {
        public bool IsTaken(in BedPlace bed) => taken.Contains(bed);
    }
}
