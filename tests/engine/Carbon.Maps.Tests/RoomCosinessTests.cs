// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>Decorated rooms (ADR-092).</summary>
public sealed class RoomCosinessTests
{
    private static readonly StructureCatalog s_catalog = StructureCatalog.LoadEmbedded();

    private readonly BuildingGrid _grid = new(TestStructures.Shipped, PieceListeners.None);
    private readonly SiteBook _sites = new();
    private readonly RecordBook _records = new();
    private readonly RoomCosinessIndex _index;

    public RoomCosinessTests()
    {
        _index = new RoomCosinessIndex(_grid, _records);
        for (int x = 0; x <= 9; x++)
        {
            this.Put(x, 0, StructureKind.WoodWall);
            this.Put(x, 9, StructureKind.WoodWall);
            this.Put(0, x, StructureKind.WoodWall);
            this.Put(9, x, StructureKind.WoodWall);
        }
    }

    [Theory]
    [InlineData(StructureKind.RugSmall, 2)]
    [InlineData(StructureKind.RugLarge, 3)]
    [InlineData(StructureKind.Chair, 1)]
    [InlineData(StructureKind.Bench, 2)]
    [InlineData(StructureKind.Painting, 3)]
    [InlineData(StructureKind.Banner, 2)]
    [InlineData(StructureKind.PottedPlant, 1)]
    [InlineData(StructureKind.FlowerVase, 2)]
    [InlineData(StructureKind.Fireplace, 4)]
    [InlineData(StructureKind.Chandelier, 5)]
    [InlineData(StructureKind.WeaponRack, 3)]
    [InlineData(StructureKind.FishTank, 5)]
    [InlineData(StructureKind.WoodTable, 1)]
    [InlineData(StructureKind.WoodShelf, 1)]
    [InlineData(StructureKind.StandingTorch, 1)]
    public void Get_OnePieceInAClosedRoom_CountsItsPoints(StructureKind kind, int points)
    {
        this.PutPiece(2, 2, kind);

        _index.Get(5, 5, s_catalog).HalfPoints.Should().Be(points * 2);
    }

    [Fact]
    public void Get_RepeatedPiece_SecondCountsHalfAndThirdNothing()
    {
        this.Put(1, 1, StructureKind.Painting);
        _index.Get(5, 5, s_catalog).HalfPoints.Should().Be(6);
        this.Put(2, 1, StructureKind.Painting);
        _index.Get(5, 5, s_catalog).HalfPoints.Should().Be(9);
        this.Put(3, 1, StructureKind.Painting);
        _index.Get(5, 5, s_catalog).HalfPoints.Should().Be(9);
    }

    [Theory]
    [InlineData(15, 0)]
    [InlineData(16, 1)]
    [InlineData(31, 1)]
    [InlineData(32, 2)]
    [InlineData(55, 2)]
    [InlineData(56, 3)]
    public void LevelOf_EachThreshold_IsReachedExactly(int halfPoints, int level) =>
        s_catalog.Rules.Cosiness.LevelOf(halfPoints).Should().Be((byte)level);

    [Fact]
    public void Get_PlacingAndRemovingAPiece_UpdatesTheLevel()
    {
        this.Put(1, 1, StructureKind.Chandelier);
        this.Put(2, 1, StructureKind.Painting);
        _index.Get(5, 5, s_catalog).Level.Should().Be(1, "5 + 3 points is warm");

        _grid.TryDemolishStructure(2, 1).Should().BeTrue();

        _index.Get(5, 5, s_catalog).Level.Should().Be(0);
    }

    [Fact]
    public void Get_OpenedOrDestroyedWall_CountsNothing()
    {
        this.Put(1, 1, StructureKind.Chandelier);
        this.Put(2, 1, StructureKind.FishTank);
        _index.Get(5, 5, s_catalog).Level.Should().Be(1);

        _grid.ApplyDamage(9, 5, 100_000f, out _).Should().BeTrue();

        _index.Get(5, 5, s_catalog).Should().Be(default(RoomCosiness));
    }

    [Fact]
    public void Get_PieceOutsideTheWalls_CountsNothing()
    {
        this.Put(12, 5, StructureKind.Chandelier);

        _index.Get(5, 5, s_catalog).HalfPoints.Should().Be(0);
        _index.Get(11, 5, s_catalog).Should().Be(default(RoomCosiness), "open ground is no room");
    }

    [Fact]
    public void Get_Blueprint_CountsNothingUntilBuilt()
    {
        ConstructionEngine engine = new(_grid, _sites, _records, s_catalog, new FakeConstructionEnvironment(), new BuildPermissionTable());
        BuildActor actor = new(77UL, 4, 4, 3);
        engine.Sites.PlaceBlueprint(actor, 4, 3, StructureKind.Chandelier, StructureRotation.North).IsSuccess.Should().BeTrue();

        _index.Get(5, 5, s_catalog).HalfPoints.Should().Be(0);
    }

    [Fact]
    public void Get_UnchangedRoom_IsNotRecomputedAndDoesNotAllocate()
    {
        this.Put(1, 1, StructureKind.Chandelier);
        _ = _index.Get(5, 5, s_catalog);
        int scans = _index.ScanCount;

        this.Put(40, 40, StructureKind.WoodWall);
        AllocationResult allocation = AllocationProbe.Measure(200, warmupIterations: 20, i => _ = _index.Get(1 + (i % 8), 5, s_catalog));

        _index.ScanCount.Should().Be(scans, "a structure far away leaves this room alone");
        allocation.Bytes.Should().Be(0);
    }

    [Fact]
    public void Get_TwoHundredPlayersStandingApartOnOpenGround_ScansEachOnce()
    {
        for (int i = 0; i < 200; i++)
        {
            _ = _index.Get(PlayerX(i), PlayerY(i), s_catalog);
        }

        int scans = _index.ScanCount;
        this.Put(5000, 5000, StructureKind.WoodWall);
        AllocationResult allocation = AllocationProbe.Measure(20, warmupIterations: 2, pass =>
        {
            for (int i = 0; i < 200; i++)
            {
                _ = _index.Get(PlayerX(i), PlayerY(i), s_catalog);
            }
        });

        scans.Should().Be(200);
        _index.ScanCount.Should().Be(scans, "a wall far away leaves every scanned area alone");
        allocation.Bytes.Should().Be(0);

        static int PlayerX(int player) => 100 + (player % 20 * 64);
        static int PlayerY(int player) => 100 + (player / 20 * 64);
    }

    [Fact]
    public void Get_WallsClosingAroundOpenGround_AreSeen()
    {
        this.Put(40, 40, StructureKind.Chandelier);
        _index.Get(41, 41, s_catalog).Should().Be(default(RoomCosiness), "nothing is closed yet");

        for (int i = 38; i <= 44; i++)
        {
            this.Put(i, 38, StructureKind.WoodWall);
            this.Put(i, 44, StructureKind.WoodWall);
            this.Put(38, i, StructureKind.WoodWall);
            this.Put(44, i, StructureKind.WoodWall);
        }

        _index.Get(41, 41, s_catalog).HalfPoints.Should().Be(10);
    }

    [Fact]
    public void TwelvePieces_NeverCollideAndPackForNoMoreThanTheyCost()
    {
        StructureDefinition[] pieces = [.. s_catalog.Definitions.Where(d => d.Type is >= StructureKind.RugSmall and <= StructureKind.FishTank)];

        pieces.Should().HaveCount(12);
        pieces.Should().OnlyContain(d => !d.IsSolid && !d.CreateTile().IsSolid && d.Minifiable && d.Rotatable && d.TrapDamage == 0f && d.CoverFraction == 0f);
    }

    private void Put(int x, int y, StructureKind kind)
    {
        s_catalog.TryGet(kind, out StructureDefinition definition).Should().BeTrue();
        StructureTile tile = definition.CreateTile();
        _grid.PlaceStructure(x, y, in tile);
    }

    private void PutPiece(int x, int y, StructureKind kind)
    {
        s_catalog.TryGet(kind, out StructureDefinition definition).Should().BeTrue();
        for (int dy = 0; dy < definition.Height; dy++)
        {
            for (int dx = 0; dx < definition.Width; dx++)
            {
                this.Put(x + dx, y + dy, kind);
            }
        }
    }
}
