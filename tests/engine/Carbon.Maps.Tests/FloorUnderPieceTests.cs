// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>ADR-192: a finished floor carries what stands on it, and a floor may be laid under what stands.</summary>
public sealed class FloorUnderPieceTests
{
    private const ulong OwnerId = 1;
    private const ulong StrangerId = 2;

    private readonly BuildingGrid _grid = new(TestStructures.Shipped, PieceListeners.None);
    private readonly SiteBook _sites = new();
    private readonly RecordBook _records = new();
    private readonly FakeConstructionEnvironment _environment = new();
    private readonly BuildPermissionTable _permissions = new();
    private readonly FakeInventory _bag = new FakeInventory()
        .With("wood_log", 500).With("wood_plank", 500).With("stone_chunk", 500).With("stone_brick", 500)
        .With("iron_ore", 500).With("iron_ingot", 500).With("rope", 500);

    private readonly ConstructionEngine _service;

    public FloorUnderPieceTests() =>
        _service = new ConstructionEngine(_grid, _sites, _records, ConstructionFixtures.Catalog, _environment, _permissions);

    private static BuildActor Owner => new(OwnerId, 0, 0, 3);

    private static BuildActor Stranger => new(StrangerId, 0, 0, 3);

    [Theory]
    [InlineData(StructureKind.RoofPillar, BiomeKind.BeachSand)]
    [InlineData(StructureKind.RoofPillar, BiomeKind.DuneDesert)]
    [InlineData(StructureKind.StoneWall, BiomeKind.MistySwamp)]
    public void PlaceBlueprint_HeavyPieceOnAFloorOverSoftGround_IsAccepted(StructureKind piece, BiomeKind ground)
    {
        _environment.SetBiome(1, 0, ground);
        this.Order(Owner, piece).Code.Should().Be(BuildOutcomeCode.InsufficientAffordance, "bare soft ground carries none");

        this.Build(Owner, StructureKind.WoodFloor);

        this.Build(Owner, piece);
        this.TypeOnTile().Should().Be(piece);
    }

    [Fact]
    public void PlaceBlueprint_PieceOnAFloorStillAFrame_IsRefusedAsASite()
    {
        _environment.SetBiome(1, 0, BiomeKind.BeachSand);
        this.Order(Owner, StructureKind.WoodFloor).IsSuccess.Should().BeTrue();

        this.Order(Owner, StructureKind.WoodWall).Code.Should().Be(BuildOutcomeCode.BlockedByConstructionSite);
    }

    [Theory]
    [InlineData(StructureKind.CookingPot)]
    [InlineData(StructureKind.WoodChest)]
    [InlineData(StructureKind.Furnace)]
    [InlineData(StructureKind.RoofPillar)]
    public void PlaceBlueprint_FloorUnderWhatStands_LiesBeneathAndLeavesThePiece(StructureKind piece)
    {
        this.Build(Owner, piece);
        _ = _grid.ApplyDamage(1, 0, 5f, out StructureTile before);

        this.Build(Owner, StructureKind.WoodFloor);

        _grid.TryGetStructure(1, 0, out StructureTile after).Should().BeTrue();
        after.Should().Be(before, "the piece keeps its hit points and state");
        _records.TryGetRecord(1, 0, out StructureRecord record).Should().BeTrue();
        record.OwnerId.Should().Be(OwnerId);
        record.FloorBeneath.Should().Be(StructureKind.WoodFloor);
        record.FloorOwnerId.Should().Be(OwnerId);
    }

    [Fact]
    public void PlaceBlueprint_FloorLaidByAFriend_IsThePieceOwnersAndGivesNoRightOnceTrustIsTaken()
    {
        this.Build(Owner, StructureKind.WoodChest);
        _permissions.Grant(OwnerId, StrangerId);
        this.Build(Stranger, StructureKind.WoodFloor);

        _permissions.Revoke(OwnerId, StrangerId);

        _records.TryGetRecord(1, 0, out StructureRecord record).Should().BeTrue();
        record.FloorOwnerId.Should().Be(OwnerId);
        _service.Upkeep.ApplyDeconstructionWork(Stranger, 1, 0, 10_000f, _bag).Code.Should().Be(BuildOutcomeCode.PermissionDenied);
        this.TypeOnTile().Should().Be(StructureKind.WoodChest);
    }

    [Fact]
    public void CancelBlueprint_FriendsFloorFrameUnderAPiece_IsTheOwnersToCancel()
    {
        this.Build(Owner, StructureKind.WoodChest);
        _permissions.Grant(OwnerId, StrangerId);
        this.Order(Stranger, StructureKind.WoodFloor).IsSuccess.Should().BeTrue();
        _permissions.Revoke(OwnerId, StrangerId);

        _service.Sites.CancelBlueprint(Stranger, 1, 0, _bag).Code.Should().Be(BuildOutcomeCode.PermissionDenied);
        _service.Sites.CancelBlueprint(Owner, 1, 0, _bag).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void PlaceBlueprint_FloorUnderAPieceOfNobody_IsTheLayers()
    {
        _grid.ForcePlaceStructure(1, 0, StructureKind.CookingPot);
        _records.SetRecord(1, 0, new StructureRecord(0, 0, 0, StructureRotation.North, StructureKind.None));

        this.Build(Stranger, StructureKind.WoodFloor);

        _records.TryGetRecord(1, 0, out StructureRecord record).Should().BeTrue();
        record.OwnerId.Should().Be(0UL);
        record.FloorOwnerId.Should().Be(StrangerId);
    }

    [Fact]
    public void PlaceBlueprint_FloorUnderAPieceWhileAFrame_IsStillTakenDownLeavingAnOrdinaryFrame()
    {
        this.Build(Owner, StructureKind.CookingPot);
        this.Order(Owner, StructureKind.WoodFloor).IsSuccess.Should().BeTrue();

        this.TakeDown(Owner);

        _grid.TryGetStructure(1, 0, out _).Should().BeFalse();
        _sites.IsReserved(1, 0).Should().BeTrue();
        this.Work(Owner).Stage.Should().Be(ConstructionStage.Complete);
        this.TypeOnTile().Should().Be(StructureKind.WoodFloor);
    }

    [Fact]
    public void PlaceBlueprint_ADifferentFloorUnderAPiece_ReplacesItAndGivesTheUpgradeShareBack()
    {
        this.Build(Owner, StructureKind.WoodChest);
        this.Build(Owner, StructureKind.WoodFloor);
        this.Order(Owner, StructureKind.WoodFloor).Code.Should().Be(BuildOutcomeCode.BlockedByExistingStructure);
        int planks = _bag.CountOf("wood_plank");
        int logs = _bag.CountOf("wood_log");

        this.Build(Owner, StructureKind.StoneFloor);

        _records.TryGetRecord(1, 0, out StructureRecord record).Should().BeTrue();
        record.FloorBeneath.Should().Be(StructureKind.StoneFloor);
        this.TypeOnTile().Should().Be(StructureKind.WoodChest);
        ConstructionFixtures.Catalog.TryGet(StructureKind.WoodFloor, out StructureDefinition wood).Should().BeTrue();
        foreach (MaterialCost cost in wood.Cost)
        {
            int back = cost.Refund(ConstructionFixtures.Catalog.Rules.DeconstructRefundFraction);
            (_bag.CountOf(cost.ItemId) - (cost.ItemId == "wood_log" ? logs : planks)).Should().Be(back);
        }
    }

    [Theory]
    [InlineData(StructureKind.WoodWall, BuildOutcomeCode.BlockedByExistingStructure)]
    [InlineData(StructureKind.FarmPlot, BuildOutcomeCode.BlockedByExistingStructure)]
    [InlineData(StructureKind.Sprinkler, BuildOutcomeCode.BlockedByExistingStructure)]
    public void PlaceBlueprint_FloorUnderWhatTakesNone_IsRefusedAndSpendsNothing(StructureKind piece, BuildOutcomeCode refusal)
    {
        this.Build(Owner, piece);

        this.Order(Owner, StructureKind.WoodFloor).Code.Should().Be(refusal);
        _sites.Count.Should().Be(0);
    }

    [Fact]
    public void PlaceBlueprint_FloorUnderAPieceOnABridge_IsRefused()
    {
        this.Build(Owner, StructureKind.WoodBridge);
        this.Build(Owner, StructureKind.WoodChest);

        this.Order(Owner, StructureKind.WoodFloor).Code.Should().Be(BuildOutcomeCode.BlockedByExistingStructure);
    }

    [Theory]
    [InlineData(StructureKind.CaveEntrance)]
    [InlineData(StructureKind.AirshipBalloon)]
    public void PlaceBlueprint_FloorUnderWhatTheWorldMade_IsRefused(StructureKind piece)
    {
        _grid.ForcePlaceStructure(1, 0, piece);
        _records.SetRecord(1, 0, new StructureRecord(0, 0, 0, StructureRotation.North, StructureKind.None));

        this.Order(Owner, StructureKind.WoodFloor).Code.Should().Be(BuildOutcomeCode.BlockedByExistingStructure);
    }

    [Fact]
    public void PlaceBlueprint_FloorUnderAFactionPiece_IsProtected()
    {
        _grid.ForcePlaceStructure(1, 0, StructureKind.CookingPot);
        _records.SetRecord(1, 0, new StructureRecord(StructureOwners.FactionRangeStart, 0, 0, StructureRotation.North, StructureKind.None));

        this.Order(Owner, StructureKind.WoodFloor).Code.Should().Be(BuildOutcomeCode.ProtectedSettlement);
    }

    [Fact]
    public void PlaceBlueprint_FloorUnderAnothersPiece_IsDeniedUntilTrusted()
    {
        this.Build(Owner, StructureKind.WoodChest);

        this.Order(Stranger, StructureKind.WoodFloor).Code.Should().Be(BuildOutcomeCode.PermissionDenied);

        _permissions.Grant(OwnerId, StrangerId);
        this.Order(Stranger, StructureKind.WoodFloor).IsSuccess.Should().BeTrue();
        _permissions.Revoke(OwnerId, StrangerId);
        this.Work(Stranger).Code.Should().Be(BuildOutcomeCode.PermissionDenied, "the right is asked again at work");
    }

    [Fact]
    public void Demolish_PieceWithAFloorLaidUnderIt_GivesTheFloorBack()
    {
        this.Build(Owner, StructureKind.CookingPot);
        this.Build(Owner, StructureKind.WoodFloor);

        this.TakeDown(Owner);

        this.TypeOnTile().Should().Be(StructureKind.WoodFloor);
        _records.TryGetRecord(1, 0, out StructureRecord record).Should().BeTrue();
        record.OwnerId.Should().Be(OwnerId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancelBlueprint_FloorFrameUnderAPiece_GivesEveryUnitBackOnce(bool pieceTakenFirst)
    {
        this.Build(Owner, StructureKind.CookingPot);
        int logs = _bag.CountOf("wood_log");
        int planks = _bag.CountOf("wood_plank");
        this.Order(Owner, StructureKind.WoodFloor).IsSuccess.Should().BeTrue();
        _ = _service.Sites.DeliverMaterials(Owner, _bag, 1, 0);
        if (pieceTakenFirst)
        {
            int heldLogs = _bag.CountOf("wood_log");
            int heldPlanks = _bag.CountOf("wood_plank");
            this.TakeDown(Owner);
            logs += _bag.CountOf("wood_log") - heldLogs;
            planks += _bag.CountOf("wood_plank") - heldPlanks;
        }

        _service.Sites.CancelBlueprint(Owner, 1, 0, _bag).IsSuccess.Should().BeTrue();
        _service.Sites.CancelBlueprint(Owner, 1, 0, _bag).Code.Should().Be(BuildOutcomeCode.NotFound);

        _bag.CountOf("wood_log").Should().Be(logs);
        _bag.CountOf("wood_plank").Should().Be(planks);
        this.TypeOnTile().Should().Be(pieceTakenFirst ? StructureKind.None : StructureKind.CookingPot);
    }

    private BuildMutationOutcome Order(BuildActor actor, StructureKind type) =>
        _service.Sites.PlaceBlueprint(actor, 1, 0, type, StructureRotation.North);

    private BuildMutationOutcome Work(BuildActor actor)
    {
        _ = _service.Sites.DeliverMaterials(actor, _bag, 1, 0);
        return _service.Sites.ApplyConstructionWork(actor, 1, 0, 10_000f, _bag);
    }

    private void Build(BuildActor actor, StructureKind type)
    {
        this.Order(actor, type).Code.Should().Be(BuildOutcomeCode.Ok, $"{type}");
        this.Work(actor).Stage.Should().Be(ConstructionStage.Complete);
    }

    private void TakeDown(BuildActor actor) =>
        _service.Upkeep.ApplyDeconstructionWork(actor, 1, 0, 10_000f, _bag).Stage.Should().Be(ConstructionStage.Removed);

    private StructureKind TypeOnTile() => _grid.TryGetStructure(1, 0, out StructureTile tile) ? tile.Type : StructureKind.None;
}
