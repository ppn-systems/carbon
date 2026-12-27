// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// ADR-136 D3: a walled-in player may break the piece that holds them. Everything here is a stranger's, and the player
/// stands at (2, 2) inside walls that run along 0 and <c>size + 1</c>.
/// </summary>
public sealed class ConfinementTests
{
    private const ulong Prisoner = 1UL;
    private const ulong Friend = 2UL;
    private const ulong Stranger = 3UL;

    private readonly BuildingGrid _grid = new(ConstructionFixtures.Catalog, PieceListeners.None);
    private readonly SiteBook _sites = new();
    private readonly RecordBook _records = new();
    private readonly FakeConstructionEnvironment _environment = new();
    private readonly BuildPermissionTable _permissions = new();
    private readonly ConstructionEngine _engine;

    public ConfinementTests() =>
        _engine = new ConstructionEngine(_grid, _sites, _records, ConstructionFixtures.Catalog, _environment, _permissions);

    private static BuildActor Inside => new(Prisoner, 2, 2, 0);

    [Fact]
    public void JudgeBlow_FourWalls_LetsTheWalledInBreakOne()
    {
        this.WallIn(size: 3);

        _engine.Rights.JudgeBlow(Inside, 2, 0).Should().Be(BuildOutcomeCode.Ok);
        _engine.Rights.JudgeBlow(Inside, 0, 0).Should().Be(BuildOutcomeCode.PermissionDenied, "a corner holds nobody in");
        _engine.Rights.JudgeStructure(Inside, 2, 0).Should().Be(BuildOutcomeCode.PermissionDenied, "only a blow is allowed");
    }

    [Fact]
    public void JudgeBlow_FromOutside_IsRefused()
    {
        this.WallIn(size: 3);

        _engine.Rights.JudgeBlow(new BuildActor(Prisoner, 2, -1, 0), 2, 0).Should().Be(BuildOutcomeCode.PermissionDenied);
    }

    [Fact]
    public void JudgeBlow_WallsAndACliff_CountsTheRockAsAWall()
    {
        this.WallIn(size: 3);
        for (int x = 1; x <= 3; x++)
        {
            this.Clear(x, 4);
            _environment.SetCliff(x, 4);
        }

        _engine.Rights.JudgeBlow(Inside, 2, 0).Should().Be(BuildOutcomeCode.Ok);
    }

    [Fact]
    public void JudgeBlow_AGapWithATreeInIt_IsAWayOut()
    {
        this.WallIn(size: 3);
        this.Clear(2, 4);
        _environment.SetProp(2, 4);

        _engine.Rights.JudgeBlow(Inside, 2, 0).Should().Be(BuildOutcomeCode.PermissionDenied, "a tree can be felled");
    }

    [Fact]
    public void JudgeBlow_AHouseWithADoor_HoldsNobody()
    {
        this.WallIn(size: 3);
        this.Clear(2, 4);
        this.Put(2, 4, StructureKind.WoodDoor);

        _engine.Rights.JudgeBlow(Inside, 2, 0).Should().Be(BuildOutcomeCode.PermissionDenied);
    }

    [Fact]
    public void JudgeBlow_ACaveWithALadder_HoldsNobody()
    {
        this.WallIn(size: 3);
        this.Clear(2, 4);
        this.Put(2, 4, StructureKind.CaveExit);

        _engine.Rights.JudgeBlow(Inside, 2, 0).Should().Be(BuildOutcomeCode.PermissionDenied);
    }

    [Theory]
    [InlineData(17, BuildOutcomeCode.Ok)]
    [InlineData(18, BuildOutcomeCode.PermissionDenied)]
    public void JudgeBlow_ARoomOfMoreTilesThanTheLimit_HoldsNobody(int size, BuildOutcomeCode expected)
    {
        this.WallIn(size);

        _engine.Rights.JudgeBlow(Inside, 2, 0).Should().Be(expected, "{0} tiles", size * size);
    }

    [Fact]
    public void JudgeBlow_AChestAmongTheWalls_IsNotToBeBroken()
    {
        this.WallIn(size: 3);
        this.Clear(2, 0);
        this.Put(2, 0, StructureKind.WoodChest);

        _engine.Rights.JudgeBlow(Inside, 2, 0).Should().Be(BuildOutcomeCode.PermissionDenied, "it stores goods");
        _engine.Rights.JudgeBlow(Inside, 1, 0).Should().Be(BuildOutcomeCode.Ok, "the chest still closes the room");
    }

    [Fact]
    public void JudgeBlow_InSteadyState_AllocatesNothing()
    {
        this.WallIn(size: 17);
        BuildOutcomeCode code = default;

        AllocationResult window = AllocationProbe.Measure(1, warmupIterations: 100, _ => code = _engine.Rights.JudgeBlow(Inside, 2, 0));

        window.Bytes.Should().Be(0L, window.ToString());
        code.Should().Be(BuildOutcomeCode.Ok);
    }

    [Fact]
    public void JudgeBlow_ASwimmerBesideAWall_IsNoPrisoner()
    {
        this.Flood(from: -20, to: 20);
        this.Put(2, 0, StructureKind.WoodWall);

        _engine.Rights.JudgeBlow(new BuildActor(Prisoner, 2, 1, 0), 2, 0).Should().Be(BuildOutcomeCode.PermissionDenied, "every hero swims");
    }

    [Fact]
    public void JudgeBlow_AHouseOnAnIslet_HoldsNobody()
    {
        this.Flood(from: -20, to: 20);
        for (int y = 1; y <= 3; y++)
        {
            for (int x = 1; x <= 3; x++)
            {
                _environment.SetHeight(x, y, 0);
            }
        }

        this.Put(2, 1, StructureKind.WoodWall);

        _engine.Rights.JudgeBlow(Inside, 2, 1).Should().Be(BuildOutcomeCode.PermissionDenied, "one swims away");
    }

    [Theory]
    [InlineData(Prisoner)]
    [InlineData(Friend)]
    [InlineData(0UL)]
    public void JudgeBlow_ClosedInByPiecesTheActorMayChange_IsNoPrisoner(ulong owner)
    {
        _permissions.Grant(Friend, Prisoner);
        this.WallIn(size: 3);
        for (int i = 0; i <= 4; i++)
        {
            this.Own(i, 4, owner);
            this.Own(0, i, owner);
            this.Own(4, i, owner);
        }

        _engine.Rights.JudgeBlow(Inside, 2, 0).Should().Be(BuildOutcomeCode.PermissionDenied, "only what others built holds somebody");
    }

    [Theory]
    [InlineData(StructureKind.StoneFloor, BuildOutcomeCode.Ok)]
    [InlineData(StructureKind.WoodBridge, BuildOutcomeCode.PermissionDenied)]
    public void JudgeBlow_ACliffWithSomethingLaidOnIt_IsCrossedOnABridgeAlone(StructureKind laid, BuildOutcomeCode expected)
    {
        this.WallIn(size: 3);
        for (int x = 1; x <= 3; x++)
        {
            this.Clear(x, 4);
            _environment.SetHeight(x, 4, 2);
            this.Put(x, 4, laid);
        }

        _engine.Rights.JudgeBlow(Inside, 2, 0).Should().Be(expected);
    }

    private void Flood(int from, int to)
    {
        for (int y = from; y <= to; y++)
        {
            for (int x = from; x <= to; x++)
            {
                _environment.SetDeepWater(x, y);
            }
        }
    }

    private void Own(int x, int y, ulong owner) =>
        _records.SetRecord(x, y, new StructureRecord(owner, 0, 0, StructureRotation.North, StructureKind.None));

    private void WallIn(int size)
    {
        for (int i = 0; i <= size + 1; i++)
        {
            this.Put(i, 0, StructureKind.WoodWall);
            this.Put(i, size + 1, StructureKind.WoodWall);
            this.Put(0, i, StructureKind.WoodWall);
            this.Put(size + 1, i, StructureKind.WoodWall);
        }
    }

    private void Put(int x, int y, StructureKind kind)
    {
        _grid.ForcePlaceStructure(x, y, kind);
        _records.SetRecord(x, y, new StructureRecord(Stranger, 0, 0, StructureRotation.North, StructureKind.None));
    }

    private void Clear(int x, int y)
    {
        _ = _grid.TryDemolishStructure(x, y);
        _records.RemoveRecord(x, y);
    }
}
