// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>A builder's queue, bridges under other pieces, and what was delivered to a site (prompt 227).</summary>
public sealed class ConstructionUpkeepTests
{
    private const ulong OwnerId = 10UL;

    private readonly BuildingGrid _grid = new(ConstructionFixtures.Catalog, PieceListeners.None);
    private readonly SiteBook _sites;
    private readonly RecordBook _records;
    private readonly FakeConstructionEnvironment _environment = new();
    private readonly ConstructionEngine _engine;

    public ConstructionUpkeepTests()
    {
        _sites = new SiteBook((_, _, _) => { });
        _records = new RecordBook((_, _, _) => { }, _grid.Bridges.NoteBeneath);
        _engine = new ConstructionEngine(_grid, _sites, _records, ConstructionFixtures.Catalog, _environment, new BuildPermissionTable());
    }

    [Fact]
    public void TryInsert_AQueuedSite_MovesItAndAFullBacklogTakesNoMore()
    {
        BuilderBacklog backlog = new();
        for (int i = 0; i < BuilderBacklog.Capacity; i++)
        {
            backlog.TryInsert(backlog.Count, i, 0).Should().BeTrue();
        }

        backlog.TryInsert(0, 100, 0).Should().BeFalse();
        backlog.TryInsert(0, 5, 0).Should().BeTrue("a queued site only moves");

        backlog.TryTake(out int x, out _).Should().BeTrue();
        x.Should().Be(5);
        backlog.Count.Should().Be(BuilderBacklog.Capacity - 1);
    }

    [Fact]
    public void IsBridgeAt_ABridgeUnderAnotherPiece_StillCounts()
    {
        _environment.SetBiome(1, 0, BiomeKind.ShallowWater);
        this.Build(1, 0, StructureKind.WoodBridge);
        this.Build(1, 0, StructureKind.StandingTorch);

        _grid.Bridges.IsBridgeAt(1, 0).Should().BeTrue();
    }

    [Fact]
    public void PlaceBlueprint_AFloorOverABridgeOnWater_IsBlockedByWater()
    {
        _environment.SetBiome(1, 0, BiomeKind.ShallowWater);
        this.Build(1, 0, StructureKind.WoodBridge);

        _engine.Sites.PlaceBlueprint(Actor(), 1, 0, StructureKind.WoodFloor, StructureRotation.North).Code
            .Should().Be(BuildOutcomeCode.BlockedByWater);
    }

    [Fact]
    public void SettleSite_ADeliveryTheCostNoLongerNames_IsLaidBesideAndTheRestCounts()
    {
        _engine.Sites.PlaceBlueprint(Actor(), 1, 0, StructureKind.WoodWall, StructureRotation.North).IsSuccess.Should().BeTrue();
        _sites.TryGetSiteAt(1, 0, out _, out _, out ConstructionSite site).Should().BeTrue();
        site.SetDelivered("coal", 4);
        site.SetDelivered("wood_log", 3);
        FakeInventory ground = new();

        _engine.Sites.SettleSite(Actor(), 1, 0, ground);

        ground.CountOf("coal").Should().Be(4);
        site.GetDelivered("coal").Should().Be(0);
        site.GetDelivered("wood_log").Should().Be(3);
        site.Stage.Should().Be(ConstructionStage.Frame, "what is left pays the whole cost");
    }

    private static BuildActor Actor() => new(OwnerId, 0, 0, 3);

    private void Build(int x, int y, StructureKind type)
    {
        FakeInventory stock = new FakeInventory().With("wood_log", 20).With("coal", 5);
        _engine.Sites.PlaceBlueprint(Actor(), x, y, type, StructureRotation.North).IsSuccess.Should().BeTrue();
        _engine.Sites.DeliverMaterials(Actor(), stock, x, y).IsSuccess.Should().BeTrue();
        _engine.Sites.ApplyConstructionWork(Actor(), x, y, 1_000f, stock).Stage.Should().Be(ConstructionStage.Complete);
    }
}
