// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Construction.Damage;
using Carbon.Application.World.Construction.Jobs;
using Carbon.Application.World.Construction.Placement;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy.Loot;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class BuildingWorkTests
{
    private const float TileSize = 32f;

    [Fact]
    public void TryCreateActor_PlayerCarryingTools_UsesItsTileAndBestToolTier()
    {
        Harness h = new();
        Entity player = h.Simulation.SpawnEntity(new Vector2((3 * TileSize) + 5f, (-2 * TileSize) + 1f), 7f);
        ItemArchetype bestTool = h.BestTool();
        ItemSlot[] inventory = [ItemSlot.Empty, new ItemSlot(bestTool.Id, 1), ItemSlot.Empty];

        h.Actors.TryCreate(player, Guid.NewGuid(), inventory, out BuildActor actor).Should().BeTrue();

        (actor.TileX, actor.TileY).Should().Be((3, -2));
        actor.ToolTier.Should().Be(bestTool.HarvestTier);
        actor.ActorId.Should().NotBe(0UL);
    }

    [Fact]
    public void TryCreateActor_SameCharacter_GetsTheSameOwnerId()
    {
        Harness h = new();
        Entity player = h.Simulation.SpawnEntity(Vector2.Zero, 7f);
        Guid character = Guid.NewGuid();

        _ = h.Actors.TryCreate(player, character, [], out BuildActor first);
        _ = h.Actors.TryCreate(player, character, [], out BuildActor second);

        second.ActorId.Should().Be(first.ActorId, "ownership must survive reconnects of the same character");
    }

    [Fact]
    public void TryCreateActor_DespawnedEntity_Fails()
    {
        Harness h = new();
        Entity player = h.Simulation.SpawnEntity(Vector2.Zero, 7f);
        h.Simulation.DespawnEntity(player);

        h.Actors.TryCreate(player, Guid.NewGuid(), [], out _).Should().BeFalse();
    }

    [Fact]
    public void DamageStructure_DestroyingAWall_ReplicatesTheEmptyTileClearsBarsAndMarksTheChunkDirty()
    {
        Harness h = new();
        h.ChunkWorld.Buildings.ForcePlaceStructure(4, 5, StructureKind.WoodWall);

        h.Strikes.ByPlayer(new BuildActor(1UL, 4, 6, 0), 4, 5, 1_000_000f);

        h.ChunkWorld.Buildings.TryGetStructure(4, 5, out _).Should().BeFalse();
        h.Outbound.Pending.StructureChanges.Should().ContainSingle(c => c.TileX == 4 && c.TileY == 5)
            .Which.StructureType.Should().Be((byte)StructureKind.None);
        h.Outbound.Pending.ConstructionChanges.Should()
            .ContainSingle(c => c.Construction.TileX == 4 && c.Construction.TileY == 5 && c.Construction.IsDeconstruction);
        h.DirtyChunks.Should().NotBeEmpty();
    }

    [Fact]
    public void DamageStructure_EmptyTile_ChangesNothing()
    {
        Harness h = new();

        h.Strikes.ByPlayer(new BuildActor(1UL, 4, 6, 0), 4, 5, 10f);

        h.Outbound.Pending.StructureChanges.Should().BeEmpty();
        h.DirtyChunks.Should().BeEmpty();
        h.ChunkWorld.Buildings.StructureCount.Should().Be(0);
    }

    [Fact]
    public void PlaceCreativeInstant_OverTheCornerOfFourChunks_MarksAllFourDirty()
    {
        Harness h = new();
        BuildMutationOutcome placed = BuildMutationOutcome.Fail(BuildOutcomeCode.InvalidArgument);
        for (int corner = 1; corner < 64 && !placed.IsSuccess; corner++)
        {
            int tile = (corner * Chunk2D.Size) - 1;
            h.DirtyChunks.Clear();
            placed = h.Creative.Place(new BuildActor(1UL, tile, tile, 0), tile, tile, StructureKind.RugLarge, StructureRotation.North);
            if (placed.IsSuccess)
            {
                h.DirtyChunks.Should().BeEquivalentTo(
                [
                    Chunk2D.PackKey(corner - 1, corner - 1),
                    Chunk2D.PackKey(corner, corner - 1),
                    Chunk2D.PackKey(corner - 1, corner),
                    Chunk2D.PackKey(corner, corner),
                ]);
            }
        }

        placed.IsSuccess.Should().BeTrue("some chunk corner near the origin takes a rug");
        (placed.Footprint.Width, placed.Footprint.Height).Should().Be((2, 2));
    }

    [Fact]
    public void StepJob_NoJob_DoesNothing()
    {
        Harness h = new();
        PlayerState builder = h.Builder(0);
        BuildJob job = builder.Build;

        h.Jobs.Advance(builder, new BuildActor(1UL, 0, 0, 0), new NoMaterials(), 10f);

        job.Kind.Should().Be(BuildJobKind.None);
        h.Outbound.Pending.ConstructionChanges.Should().BeEmpty();
    }

    [Fact]
    public void ToOutcome_ReportsTheRevisionOnlyOnSuccess()
    {
        BuildReplies.ToOutcome(BuildMutationOutcome.Fail(BuildOutcomeCode.PermissionDenied), 7U)
            .Should().Be(new WorldMutationOutcome(OpStatus.Forbidden, 0U));
    }

    [Fact]
    public void ChunkRevision_UnmodifiedChunk_IsZero()
    {
        Harness h = new();

        BuildReplies.RevisionAt(h.ChunkWorld, 100, 100).Should().Be(0U);
    }

    [Fact]
    public void PlaceBlueprint_OneEmptyFrameTooMany_IsRefusedAndAFrameWithMaterialStillGoesUp()
    {
        Harness h = new();
        int open = 0;
        for (int i = 0; open < 64 && i < 4096; i++)
        {
            int x = i % 64;
            int y = i / 64;
            if (h.Orders.Place(new BuildActor(1UL, x, y, 1), new BuildJob(), new NoMaterials(), new PiecePlacement(x, y, StructureKind.WoodFloor, StructureRotation.North), 0, out _).IsSuccess)
            {
                open++;
            }
        }

        open.Should().Be(64);
        BuildMutationOutcome refused = BuildMutationOutcome.Fail(BuildOutcomeCode.InvalidArgument);
        BuildMutationOutcome paid = refused;
        for (int i = 0; !paid.IsSuccess && i < 4096; i++)
        {
            int x = i % 64;
            int y = 64 + (i / 64);
            BuildActor actor = new(1UL, x, y, 1);
            BuildJob job = new();
            BuildMutationOutcome empty = h.Orders.Place(actor, job, new NoMaterials(), new PiecePlacement(x, y, StructureKind.WoodFloor, StructureRotation.North), 0, out bool heldBack);
            if (heldBack)
            {
                refused = empty;
                paid = h.Orders.Place(actor, job, new EndlessMaterials(), new PiecePlacement(x, y, StructureKind.WoodFloor, StructureRotation.North), 0, out _);
            }
        }

        refused.Code.Should().Be(BuildOutcomeCode.PermissionDenied);
        paid.IsSuccess.Should().BeTrue("a frame with material has no limit");
    }

    [Fact]
    public void StepJob_AStoredSiteWithAnItemItsCostNoLongerNames_LaysItBesideAndMarksTheChunk()
    {
        Harness h = new();
        PlayerState builder = h.Builder(0);
        BuildJob job = builder.Build;
        ConstructionSite? site = null;
        int x = 0;
        for (; site is null && x < 64; x++)
        {
            if (h.Orders.Place(new BuildActor(1UL, x, 0, 1), job, new NoMaterials(), new PiecePlacement(x, 0, StructureKind.WoodFloor, StructureRotation.North), 0, out _).IsSuccess)
            {
                _ = h.ChunkWorld.SiteBook.TryGetSiteAt(x, 0, out _, out _, out site);
            }
        }

        site.Should().NotBeNull();
        site!.SetDelivered("coal", 4);
        h.DirtyChunks.Clear();

        h.Jobs.Advance(builder, new BuildActor(1UL, job.TileX, 0, 1), new NoMaterials(), 1f);

        h.Drops.Should().ContainSingle().Which.Item.Quantity.Should().Be(4);
        site.GetDelivered("coal").Should().Be(0);
        h.DirtyChunks.Should().NotBeEmpty();
    }

    private sealed class EndlessMaterials : IMaterialSource
    {
        public int CountOf(string itemId) => 1_000;

        public int Take(string itemId, int quantity) => quantity;

        public void Add(string itemId, int quantity)
        {
        }
    }

    private sealed class Harness
    {
        private readonly ItemRules _rules = ItemRules.LoadShippedDefaults();
        private readonly BuildingRig _rig;

        public Harness()
        {
            this.ChunkWorld = new ChunkWorld2D(new ProceduralWorldGenerator(42UL), TileSize, 0.0008f);
            _rig = new BuildingRig(this.ChunkWorld, this.Simulation, TestTables.Of(_rules), TileSize);
        }

        public WorldSimulation Simulation { get; } = new();

        public ChunkWorld2D ChunkWorld { get; }

        public OutboundTickBuffer Outbound => _rig.Outbound;

        public HashSet<long> DirtyChunks => _rig.DirtyChunks;

        public IEnumerable<GroundDrop> Drops => _rig.Loot.Entries;

        public BuildActors Actors => _rig.Actors;

        public CreativeBuilding Creative => _rig.Creative;

        public JobWork Jobs => _rig.Jobs;

        public OrderPlacement Orders => _rig.Orders;

        public StructureStrikes Strikes => _rig.Strikes;

        public PlayerState Builder(int tileX) => BuildingRig.Builder(this.Simulation, 1UL, tileX, 0, TileSize);

        public ItemArchetype BestTool()
        {
            ItemArchetype? best = null;
            foreach (ItemArchetype item in _rules.Items.All)
            {
                if (item.Category == ItemCategory.Tool &&
                    (item.Capabilities & ToolCapabilities.Build) != 0 &&
                    (best is null || item.HarvestTier > best.HarvestTier))
                {
                    best = item;
                }
            }

            return best ?? throw new InvalidOperationException("The shipped catalog has no builder hammers.");
        }
    }

    private sealed class NoMaterials : IMaterialSource
    {
        public int CountOf(string itemId) => 0;

        public int Take(string itemId, int quantity) => 0;

        public void Add(string itemId, int quantity)
        {
        }
    }
}
