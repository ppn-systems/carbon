// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Contracts.Common;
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

public sealed class ConstructionLifecycleTests
{
    private const ulong OwnerId = 1;
    private const ulong StrangerId = 2;

    private readonly BuildingGrid _grid = new(TestStructures.Shipped, PieceListeners.None);
    private readonly SiteBook _sites = new();
    private readonly RecordBook _records = new();
    private readonly FakeConstructionEnvironment _environment = new();
    private readonly BuildPermissionTable _permissions = new();
    private readonly ConstructionEngine _service;

    public ConstructionLifecycleTests() =>
        _service = new ConstructionEngine(_grid, _sites, _records, ConstructionFixtures.Catalog, _environment, _permissions);

    private static BuildActor Owner(int x = 0, int y = 0, byte toolTier = 3) => new(OwnerId, x, y, toolTier);

    private static BuildActor Stranger(int x = 0, int y = 0) => new(StrangerId, x, y, 3);

    private static FakeInventory RichInventory() => new FakeInventory()
        .With("wood_log", 100).With("wood_plank", 100).With("stone_chunk", 100).With("stone_brick", 100)
        .With("iron_ore", 100).With("iron_ingot", 100);

    [Fact]
    public void PlaceBlueprint_OnWater_ReturnsBlockedByWater()
    {
        _environment.SetBiome(1, 0, BiomeKind.ShallowWater);

        BuildMutationOutcome result = _service.Sites.PlaceBlueprint(Owner(), 1, 0, StructureKind.WoodWall, StructureRotation.North);

        result.Code.Should().Be(BuildOutcomeCode.BlockedByWater);
        result.ToOpStatus().Should().Be(OpStatus.Invalid);
        _sites.Count.Should().Be(0, "a rejected placement must not leave a blueprint");
    }

    [Fact]
    public void PlaceBlueprint_OnCliffOrPartlyOverWater_IsRejected()
    {
        _environment.SetCliff(1, 0);
        _service.Sites.PlaceBlueprint(Owner(), 1, 0, StructureKind.WoodWall, StructureRotation.North).Code
            .Should().Be(BuildOutcomeCode.BlockedByCliff);

        // A 2x1 workbench whose second tile is water is rejected as a whole.
        _environment.SetBiome(3, 1, BiomeKind.DeepOcean);
        _service.Sites.PlaceBlueprint(Owner(), 2, 1, StructureKind.Workbench, StructureRotation.North).Code
            .Should().Be(BuildOutcomeCode.BlockedByWater);
    }

    [Fact]
    public void PlaceBlueprint_StoneWallOnSand_ReturnsInsufficientAffordance()
    {
        _environment.SetBiome(1, 0, BiomeKind.BeachSand);

        _service.Sites.PlaceBlueprint(Owner(), 1, 0, StructureKind.StoneWall, StructureRotation.North).Code
            .Should().Be(BuildOutcomeCode.InsufficientAffordance);
        _service.Sites.PlaceBlueprint(Owner(), 1, 0, StructureKind.WoodWall, StructureRotation.North).Code
            .Should().Be(BuildOutcomeCode.Ok, "medium affordance sand bears wooden walls");
    }

    [Fact]
    public void PlaceBlueprint_OverlappingSiteStructurePropOrEntity_IsRejected()
    {
        _service.Sites.PlaceBlueprint(Owner(), 0, 1, StructureKind.Workbench, StructureRotation.North).IsSuccess.Should().BeTrue();
        _service.Sites.PlaceBlueprint(Owner(), 1, 1, StructureKind.WoodWall, StructureRotation.North).Code
            .Should().Be(BuildOutcomeCode.BlockedByConstructionSite, "the workbench footprint covers (1,1)");

        this.BuildComplete(1, -1, StructureKind.WoodWall);
        _service.Sites.PlaceBlueprint(Owner(), 1, -1, StructureKind.WoodChest, StructureRotation.North).Code
            .Should().Be(BuildOutcomeCode.BlockedByExistingStructure);

        _environment.SetProp(-1, 0);
        _service.Sites.PlaceBlueprint(Owner(), -1, 0, StructureKind.WoodWall, StructureRotation.North).Code
            .Should().Be(BuildOutcomeCode.BlockedByNaturalObstacle);

        _environment.SetEntity(-1, 1, present: true);
        _service.Sites.PlaceBlueprint(Owner(), -1, 1, StructureKind.WoodWall, StructureRotation.North).Code
            .Should().Be(BuildOutcomeCode.BlockedByEntity);
        _service.Sites.PlaceBlueprint(Owner(), -1, 1, StructureKind.WoodFloor, StructureRotation.North).Code
            .Should().Be(BuildOutcomeCode.Ok, "floors do not block entities");
    }

    [Fact]
    public void PlaceDeliverWorkComplete_WoodWall_ConsumesMaterialsAndRegistersOwnedStructure()
    {
        FakeInventory inventory = new FakeInventory().With("wood_log", 7);

        BuildMutationOutcome placed = _service.Sites.PlaceBlueprint(Owner(), 1, 0, StructureKind.WoodWall, StructureRotation.North);
        placed.Stage.Should().Be(ConstructionStage.Blueprint);
        inventory.CountOf("wood_log").Should().Be(7, "blueprints consume nothing");
        _grid.TryGetStructure(1, 0, out _).Should().BeFalse("a blueprint is not a structure yet");

        _service.Sites.ApplyConstructionWork(Owner(), 1, 0, 10f).Code.Should().Be(BuildOutcomeCode.MaterialsNotDelivered);

        BuildMutationOutcome delivered = _service.Sites.DeliverMaterials(Owner(), inventory, 1, 0);
        delivered.Stage.Should().Be(ConstructionStage.Frame);
        inventory.CountOf("wood_log").Should().Be(4, "a wood wall costs 3 wood logs");

        // 120 work points at 10 per tick: 11 ticks keep it a frame, the 12th completes it.
        for (int tick = 0; tick < 11; tick++)
        {
            _service.Sites.ApplyConstructionWork(Owner(), 1, 0, 10f).Stage.Should().Be(ConstructionStage.Frame);
        }

        BuildMutationOutcome completed = _service.Sites.ApplyConstructionWork(Owner(), 1, 0, 10f);
        completed.Stage.Should().Be(ConstructionStage.Complete);
        completed.Progress.Should().Be(1f);
        _sites.Count.Should().Be(0);
        _grid.TryGetStructure(1, 0, out StructureTile wall).Should().BeTrue();
        wall.Type.Should().Be(StructureKind.WoodWall);
        wall.MaxDurability.Should().Be(150f);
        _grid.IsSolidAt(1, 0).Should().BeTrue();
        _records.TryGetRecord(1, 0, out StructureRecord record).Should().BeTrue();
        record.OwnerId.Should().Be(OwnerId);
    }

    [Fact]
    public void DeliverMaterials_WithEmptyInventory_ReturnsInsufficientMaterialsAndPartialDeliveryStaysBlueprint()
    {
        _service.Sites.PlaceBlueprint(Owner(), 1, 0, StructureKind.WoodWall, StructureRotation.North);

        BuildMutationOutcome none = _service.Sites.DeliverMaterials(Owner(), new FakeInventory(), 1, 0);
        none.Code.Should().Be(BuildOutcomeCode.InsufficientMaterials);
        none.ToOpStatus().Should().Be(OpStatus.Conflict);

        FakeInventory partial = new FakeInventory().With("wood_log", 2);
        BuildMutationOutcome some = _service.Sites.DeliverMaterials(Owner(), partial, 1, 0);
        some.Code.Should().Be(BuildOutcomeCode.Ok);
        some.Stage.Should().Be(ConstructionStage.Blueprint, "1 wood log is still missing");
        partial.CountOf("wood_log").Should().Be(0);

        _service.Sites.DeliverMaterials(Owner(), new FakeInventory().With("wood_log", 10), 1, 0).Stage
            .Should().Be(ConstructionStage.Frame);
    }

    [Fact]
    public void CancelBlueprint_AfterPartialDelivery_RefundsEveryDeliveredUnit()
    {
        this.BuildComplete(1, -1, StructureKind.StoneWall);
        this.BuildComplete(1, 1, StructureKind.StoneWall);
        _service.Sites.PlaceBlueprint(Owner(), 1, 0, StructureKind.StoneDoor, StructureRotation.North).IsSuccess.Should().BeTrue();

        FakeInventory inventory = new FakeInventory().With("stone_chunk", 3).With("wood_log", 1);
        _service.Sites.DeliverMaterials(Owner(), inventory, 1, 0).Stage.Should().Be(ConstructionStage.Blueprint);

        FakeInventory refund = new();
        BuildMutationOutcome cancelled = _service.Sites.CancelBlueprint(Owner(), 1, 0, refund);

        cancelled.Stage.Should().Be(ConstructionStage.Removed);
        refund.CountOf("stone_chunk").Should().Be(3);
        refund.CountOf("wood_log").Should().Be(1);
        _sites.Count.Should().Be(0);
    }

    [Fact]
    public void PlaceBlueprint_DoorWithoutOppositeWalls_ReturnsRequiresWallsOnSides()
    {
        _service.Sites.PlaceBlueprint(Owner(), 1, 0, StructureKind.WoodDoor, StructureRotation.North).Code
            .Should().Be(BuildOutcomeCode.RequiresWallsOnSides);

        // Wall blueprints count, so a doorway can be planned together with its walls.
        _service.Sites.PlaceBlueprint(Owner(), 0, 0, StructureKind.WoodWall, StructureRotation.North);
        _service.Sites.PlaceBlueprint(Owner(), 2, 0, StructureKind.WoodWall, StructureRotation.North);
        _service.Sites.PlaceBlueprint(Owner(), 1, 0, StructureKind.WoodDoor, StructureRotation.North).Code
            .Should().Be(BuildOutcomeCode.Ok);
    }

    [Fact]
    public void PlaceBlueprint_DoorBetweenNorthSouthWalls_AutoOrientsEastAndSupportsExplicitRotation()
    {
        // Vertical wall run at x=4: walls at (4,0) and (4,2); door placed at (4,1) with North snaps to East.
        this.BuildComplete(4, 0, StructureKind.WoodWall, actorX: 4, actorY: 1);
        this.BuildComplete(4, 2, StructureKind.WoodWall, actorX: 4, actorY: 1);

        BuildMutationOutcome nsDoor = _service.Sites.PlaceBlueprint(Owner(4, 1), 4, 1, StructureKind.WoodDoor, StructureRotation.North);
        nsDoor.Code.Should().Be(BuildOutcomeCode.Ok);
        _sites.TryGetSiteAt(4, 1, out _, out _, out ConstructionSite nsSite).Should().BeTrue();
        nsSite.Rotation.Should().Be(StructureRotation.East, "N-S doorway auto-aligns vertically");

        // Four-way junction at (10,10): explicit West rotation is preserved because WoodDoor is rotatable.
        this.BuildComplete(10, 9, StructureKind.WoodWall, actorX: 10, actorY: 10);
        this.BuildComplete(10, 11, StructureKind.WoodWall, actorX: 10, actorY: 10);
        this.BuildComplete(9, 10, StructureKind.WoodWall, actorX: 10, actorY: 10);
        this.BuildComplete(11, 10, StructureKind.WoodWall, actorX: 10, actorY: 10);

        BuildMutationOutcome junctionDoor = _service.Sites.PlaceBlueprint(Owner(10, 10), 10, 10, StructureKind.WoodDoor, StructureRotation.West);
        junctionDoor.Code.Should().Be(BuildOutcomeCode.Ok);
        _sites.TryGetSiteAt(10, 10, out _, out _, out ConstructionSite junctionSite).Should().BeTrue();
        junctionSite.Rotation.Should().Be(StructureRotation.West);
    }

    [Fact]
    public void ApplyDeconstructionWork_CompletedWallOfRoom_RefundsFractionAndUpdatesAutotileAndRooms()
    {
        // 3x3 ring of wood walls around the interior tile (1,1).
        for (int y = 0; y <= 2; y++)
        {
            for (int x = 0; x <= 2; x++)
            {
                if (x != 1 || y != 1)
                {
                    this.BuildComplete(x, y, StructureKind.WoodWall, actorX: 1, actorY: 1);
                }
            }
        }

        _grid.Roofs.IsRoofedAt(1, 1).Should().BeTrue("the interior is enclosed and supported");
        _grid.TryGetStructure(0, 0, out StructureTile corner).Should().BeTrue();
        corner.Connectivity.Should().Be(WallConnectivityMask.East | WallConnectivityMask.South);

        FakeInventory refund = new();
        BuildMutationOutcome progress = _service.Upkeep.ApplyDeconstructionWork(Owner(1, 1), 1, 0, 30f, refund);
        progress.Stage.Should().Be(ConstructionStage.Complete, "deconstruction needs 60 work (50% of 120)");
        progress.Progress.Should().BeApproximately(0.5f, 0.001f);

        BuildMutationOutcome removed = _service.Upkeep.ApplyDeconstructionWork(Owner(1, 1), 1, 0, 30f, refund);

        removed.Stage.Should().Be(ConstructionStage.Removed);
        refund.CountOf("wood_log").Should().Be(2, "75% of 3 wood logs, rounded down");
        _grid.TryGetStructure(1, 0, out _).Should().BeFalse();
        _records.TryGetRecord(1, 0, out _).Should().BeFalse();
        _grid.TryGetStructure(0, 0, out corner).Should().BeTrue();
        corner.Connectivity.Should().Be(WallConnectivityMask.South, "the east neighbor wall was removed");
        _grid.Roofs.IsRoofedAt(1, 1).Should().BeFalse("the room is no longer enclosed");
    }

    [Fact]
    public void ApplyDeconstructionWork_AfterAnotherPieceStandsOnTheTile_NeedsItsWholeWork()
    {
        this.BuildComplete(1, 0, StructureKind.WoodWall);
        FakeInventory refund = new();
        _service.Upkeep.ApplyDeconstructionWork(Owner(), 1, 0, 30f, refund).Stage.Should().Be(ConstructionStage.Complete);

        this.BuildComplete(1, 0, StructureKind.StoneWall);
        _ = ConstructionFixtures.Catalog.TryGet(StructureKind.StoneWall, out StructureDefinition stone);
        float whole = stone.WorkAmount * ConstructionFixtures.Catalog.Rules.DeconstructWorkFraction;

        BuildMutationOutcome almost = _service.Upkeep.ApplyDeconstructionWork(Owner(), 1, 0, whole - 1f, refund);

        almost.Stage.Should().Be(ConstructionStage.Complete, "the work done on the wooden wall went with it");
        almost.Progress.Should().BeApproximately((whole - 1f) / whole, 0.001f);
        _service.Upkeep.ApplyDeconstructionWork(Owner(), 1, 0, 1f, refund).Stage.Should().Be(ConstructionStage.Removed);
    }

    [Fact]
    public void ApplyDeconstructionWork_ByStranger_IsDeniedUntilOwnerGrantsAccess()
    {
        this.BuildComplete(1, 0, StructureKind.WoodWall);
        FakeInventory refund = new();

        BuildMutationOutcome denied = _service.Upkeep.ApplyDeconstructionWork(Stranger(), 1, 0, 1000f, refund);
        denied.Code.Should().Be(BuildOutcomeCode.PermissionDenied);
        denied.ToOpStatus().Should().Be(OpStatus.Forbidden);
        _grid.TryGetStructure(1, 0, out _).Should().BeTrue();

        _service.Sites.CancelBlueprint(Stranger(), 1, 0, refund).Code.Should().Be(BuildOutcomeCode.NotFound);

        _permissions.Grant(OwnerId, StrangerId);
        _service.Upkeep.ApplyDeconstructionWork(Stranger(), 1, 0, 1000f, refund).Stage.Should().Be(ConstructionStage.Removed);
    }

    [Fact]
    public void CancelOrDeliver_ByStrangerOnOwnersBlueprint_IsDenied()
    {
        _service.Sites.PlaceBlueprint(Owner(), 1, 0, StructureKind.WoodWall, StructureRotation.North);

        _service.Sites.CancelBlueprint(Stranger(), 1, 0, new FakeInventory()).Code.Should().Be(BuildOutcomeCode.PermissionDenied);
        _service.Sites.DeliverMaterials(Stranger(), RichInventory(), 1, 0).Code.Should().Be(BuildOutcomeCode.PermissionDenied);
        _sites.Count.Should().Be(1);
    }

    [Fact]
    public void ApplyConstructionWork_OutOfReachOrLowToolTier_IsRejected()
    {
        _service.Sites.PlaceBlueprint(Owner(), 1, 0, StructureKind.MetalWall, StructureRotation.North);
        _service.Sites.DeliverMaterials(Owner(), RichInventory(), 1, 0);

        _service.Sites.ApplyConstructionWork(Owner(x: 10, y: 0), 1, 0, 10f).Code.Should().Be(BuildOutcomeCode.OutOfReach);
        _service.Sites.ApplyConstructionWork(Owner(toolTier: 1), 1, 0, 10f).Code.Should().Be(BuildOutcomeCode.ToolTierTooLow);
        _service.Sites.PlaceBlueprint(Owner(x: 100), 5, 5, StructureKind.WoodWall, StructureRotation.North).Code
            .Should().Be(BuildOutcomeCode.OutOfReach);
    }

    [Fact]
    public void ApplyConstructionWork_EntityInsideFootprint_WaitsUntilTileIsClear()
    {
        _service.Sites.PlaceBlueprint(Owner(), 1, 0, StructureKind.WoodWall, StructureRotation.North);
        _service.Sites.DeliverMaterials(Owner(), RichInventory(), 1, 0);
        _environment.SetEntity(1, 0, present: true);

        _service.Sites.ApplyConstructionWork(Owner(), 1, 0, 500f).Code.Should().Be(BuildOutcomeCode.BlockedByEntity);
        _grid.TryGetStructure(1, 0, out _).Should().BeFalse("walls never trap entities");

        _environment.SetEntity(1, 0, present: false);
        _service.Sites.ApplyConstructionWork(Owner(), 1, 0, 1f).Stage.Should().Be(ConstructionStage.Complete);
    }

    [Fact]
    public void ApplyDamage_UntilDestroyed_RemovesStructureAndDropsSmallerFraction()
    {
        this.BuildComplete(1, 0, StructureKind.WoodChest);
        FakeInventory drops = new();

        BuildMutationOutcome hit = _service.Raids.ApplyDamage(1, 0, 40f, drops);
        hit.Stage.Should().Be(ConstructionStage.Complete);
        hit.Progress.Should().BeApproximately(0.5f, 0.001f);

        BuildMutationOutcome destroyed = _service.Raids.ApplyDamage(1, 0, 40f, drops);

        destroyed.Stage.Should().Be(ConstructionStage.Removed);
        drops.CountOf("wood_plank").Should().Be(1, "25% of 6 planks, rounded down");
        _grid.TryGetStructure(1, 0, out _).Should().BeFalse("destroyed structures do not linger as rubble");
    }

    [Fact]
    public void PlaceBlueprint_StoveRequiresFloor_AndDeconstructionRestoresTheFloor()
    {
        _service.Sites.PlaceBlueprint(Owner(), 1, 0, StructureKind.Stove, StructureRotation.North).Code
            .Should().Be(BuildOutcomeCode.RequiresFloor);

        this.BuildComplete(1, 0, StructureKind.WoodFloor);
        _service.Sites.PlaceBlueprint(Owner(), 1, 0, StructureKind.WoodFloor, StructureRotation.North).Code
            .Should().Be(BuildOutcomeCode.BlockedByExistingStructure, "floors do not stack");

        this.BuildComplete(1, 0, StructureKind.Stove);
        _grid.TryGetStructure(1, 0, out StructureTile stove).Should().BeTrue();
        stove.Type.Should().Be(StructureKind.Stove);
        _records.TryGetRecord(1, 0, out StructureRecord record).Should().BeTrue();
        record.FloorBeneath.Should().Be(StructureKind.WoodFloor);

        _service.Upkeep.ApplyDeconstructionWork(Owner(), 1, 0, 1000f, new FakeInventory()).Stage.Should().Be(ConstructionStage.Removed);

        _grid.TryGetStructure(1, 0, out StructureTile floor).Should().BeTrue();
        floor.Type.Should().Be(StructureKind.WoodFloor);
    }

    [Fact]
    public void PlaceBlueprint_RotatedWorkbench_OccupiesRotatedFootprintAndDeconstructsAsOne()
    {
        _service.Sites.PlaceBlueprint(Owner(), 1, 0, StructureKind.WoodChest, StructureRotation.East).Code
            .Should().Be(BuildOutcomeCode.RotationNotAllowed);

        this.BuildComplete(1, 0, StructureKind.Workbench, StructureRotation.East);

        _grid.TryGetStructure(1, 0, out StructureTile top).Should().BeTrue();
        _grid.TryGetStructure(1, 1, out StructureTile bottom).Should().BeTrue("East rotation turns the 2x1 bench into 1x2");
        top.Type.Should().Be(StructureKind.Workbench);
        bottom.Type.Should().Be(StructureKind.Workbench);
        _grid.TryGetStructure(2, 0, out _).Should().BeFalse();

        FakeInventory refund = new();
        BuildMutationOutcome removed = _service.Upkeep.ApplyDeconstructionWork(Owner(), 1, 1, 1000f, refund);

        removed.Stage.Should().Be(ConstructionStage.Removed);
        removed.Footprint.Should().Be(new Footprint(1, 0, 1, 2));
        _grid.StructureCount.Should().Be(0);
        refund.CountOf("wood_log").Should().Be(4, "75% of 6 wood logs, rounded down");
    }

    [Fact]
    public void ImportSite_PushedSite_ReservesFootprintForPreviewUntilForgotten()
    {
        _sites.ImportSite(StructureKind.Workbench, StructureRotation.North, new Footprint(1, 0, 2, 1), ConstructionStage.Frame, 30f);

        _service.Placement.Validate(2, 0, StructureKind.WoodWall, StructureRotation.North).Should().Be(BuildOutcomeCode.BlockedByConstructionSite);
        _sites.ForgetSite(1, 0).Should().BeTrue();
        _service.Placement.Validate(2, 0, StructureKind.WoodWall, StructureRotation.North).Should().Be(BuildOutcomeCode.Ok);
    }

    [Fact]
    public void BuildMutationResult_EveryCode_MapsToAnOpStatus()
    {
        foreach (BuildOutcomeCode code in Enum.GetValues<BuildOutcomeCode>())
        {
            OpStatus status = BuildMutationOutcome.Fail(code).ToOpStatus();
            (code == BuildOutcomeCode.Ok).Should().Be(status == OpStatus.Ok, $"{code} maps to {status}");
        }

        Enum.GetValues<BuildOutcomeCode>().Distinct().Count().Should().Be(Enum.GetValues<BuildOutcomeCode>().Length);
    }

    private void BuildComplete(
        int x,
        int y,
        StructureKind type,
        StructureRotation rotation = StructureRotation.North,
        int actorX = 0,
        int actorY = 0)
    {
        BuildActor actor = Owner(actorX, actorY);
        _service.Sites.PlaceBlueprint(actor, x, y, type, rotation).Code.Should().Be(BuildOutcomeCode.Ok, $"{type} placement at ({x},{y})");
        _service.Sites.DeliverMaterials(actor, RichInventory(), x, y).Stage.Should().Be(ConstructionStage.Frame);
        _service.Sites.ApplyConstructionWork(actor, x, y, 10_000f).Stage.Should().Be(ConstructionStage.Complete);
    }
}
