// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Core;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy.Trading;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Villages;
using Carbon.Maps.Settlements;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class VillagePopulationTests
{
    private const uint NpcLayer = 4U;

    [Fact]
    public void PopulateAround_TwiceAtTheSpawn_DoesNotSpawnSanctuaryBlacksmithAndPopulatesEachChunkOnce()
    {
        Harness h = new();
        Vector2 spawn = h.Chunks.SpawnWorldPosition;
        h.Chunks.UpdateAroundPosition(spawn, chunkRadius: 2, evictionRadius: 8);

        h.Population.PopulateAround(spawn, radius: 1);
        int actorsAfterFirst = h.Actors.Count;
        h.Population.PopulateAround(spawn, radius: 1);

        h.Actors.Values.Count(a => a.ArchetypeId == WorldActorCatalog.MasterBlacksmith && Near(a.HomePos, spawn, 10f)).Should().Be(0);
        h.Actors.Count.Should().Be(actorsAfterFirst, "chunks are populated once");
        h.Population.PopulatedChunkCount.Should().Be(9);
    }

    [Fact]
    public void PopulateAround_TravelOutAndBack_KeepsOnlyResidentChunksAndSpawnsNothingTwice()
    {
        Harness h = new();
        const float chunkWorld = Chunk2D.Size * 32f;
        Vector2 spawn = h.Chunks.SpawnWorldPosition;
        Vector2 start = new((MathF.Floor(spawn.X / chunkWorld) + 0.5f) * chunkWorld, (MathF.Floor(spawn.Y / chunkWorld) + 0.5f) * chunkWorld);
        int actorsOut = 0;
        for (int leg = 0; leg < 2; leg++)
        {
            for (int i = 0; i <= 30; i++)
            {
                int c = leg == 0 ? i : 30 - i;
                Vector2 at = start + new Vector2(c * chunkWorld, 0f);
                h.Chunks.UpdateAroundPosition(at, chunkRadius: 2, evictionRadius: 8);
                h.Population.PopulateAround(at, radius: 2);
            }

            actorsOut = leg == 0 ? h.Actors.Count : actorsOut;
        }

        h.Actors.Count.Should().Be(actorsOut, "the way back passes only sites already populated");

        // ALLOC-7: an evicted chunk leaves the set; the 35 columns of 5 passed are not all kept.
        h.Population.PopulatedChunkCount.Should().BeLessThanOrEqualTo(h.Chunks.Chunks.ActiveCount);
    }

    [Fact]
    public void PopulateAround_ChunksNotLoaded_RecordsNoneUntilTheyAre()
    {
        Harness h = new();
        Vector2 far = new(100.5f * Chunk2D.Size * 32f, 0.5f * Chunk2D.Size * 32f);

        h.Population.PopulateAround(far, radius: 2);
        int before = h.Population.PopulatedChunkCount;
        h.Chunks.UpdateAroundPosition(far, chunkRadius: 2, evictionRadius: 8);
        h.Population.PopulateAround(far, radius: 2);

        before.Should().Be(0, "a chunk not loaded is not recorded, so no eviction would ever remove it");
        h.Population.PopulatedChunkCount.Should().Be(25);
    }

    [Fact]
    public void Spawn_Npc_IsPassiveOnTheNpcLayer()
    {
        Harness h = new();
        NpcActorProfile meta = Meta();

        h.Spawner.Spawn(in meta);

        h.Simulation.TryGetEntityByNetworkId(h.Actors.Keys.Single(), out Entity entity).Should().BeTrue();
        h.Simulation.Entities.GetCollider(entity).Layer.Should().Be(NpcLayer);
        h.Simulation.Entities.GetAttachmentStore<ThreatTable>().TryGet(entity, out _).Should().BeFalse();
        AiBrainComponent brain = h.Simulation.Entities.GetComponent<AiBrainComponent>(entity);
        brain.AggroRadius.Should().Be(0f);
        brain.TargetLayerMask.Should().Be(0U);
    }

    [Fact]
    public void PopulateAround_Village_BuildsItOnceWithOneGuardAndTheBlacksmithAtTheForge()
    {
        Harness h = new(withVillages: true);
        PointOfInterest village = FindVillage((ProceduralWorldGenerator)h.Chunks.Generator);
        Vector2 centre = new((village.TileX + 0.5f) * 32f, (village.TileY + 0.5f) * 32f);
        h.Chunks.UpdateAroundPosition(centre, chunkRadius: 2, evictionRadius: 8);

        h.Population.PopulateAround(centre, radius: 2);
        int structures = h.Chunks.Buildings.StructureCount;
        int actors = h.Actors.Count;
        h.Population.PopulateAround(centre, radius: 2);
        h.Sites.EnsureBuilt(Chunk2D.ToChunkCoord(village.TileX), Chunk2D.ToChunkCoord(village.TileY));

        structures.Should().BeGreaterThan(100, "the village is built from real structures");
        h.Chunks.Buildings.StructureCount.Should().Be(structures, "a village is built once");
        h.Actors.Count.Should().Be(actors);
        h.Dirty.Should().NotBeEmpty("built chunks are persisted");
        h.Actors.Values.Count(a => a.ArchetypeId == WorldActorCatalog.VillageGuard && Near(a.HomePos, centre, 3f)).Should().Be(1, "one guard per village, not one per chunk");
        NpcActorProfile smith = h.Actors.Values.Single(a => a.ArchetypeId == WorldActorCatalog.MasterBlacksmith && Near(a.HomePos, centre, village.Radius));
        h.Sites.TryFindNpcTile(village, VillageBuildingRole.Smithy, out int sx, out int sy).Should().BeTrue();
        smith.HomePos.Should().Be(new Vector2((sx + 0.5f) * 32f, (sy + 0.5f) * 32f), "the blacksmith works at the smithy");
        bool anvilNear = false;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                anvilNear |= h.Chunks.Buildings.TryGetStructure(sx + dx, sy + dy, out StructureTile t) && t.Type == StructureKind.ForgeAnvil;
            }
        }

        anvilNear.Should().BeTrue("the smithy's NPC spot is next to its forge anvil");
    }

    [Fact]
    public void PopulateAround_Village_SpawnsAllFiveDistinctTradersWithoutColliding()
    {
        Harness h = new(withVillages: true);
        PointOfInterest village = FindVillageWithAllTraders((ProceduralWorldGenerator)h.Chunks.Generator);
        Vector2 centre = new((village.TileX + 0.5f) * 32f, (village.TileY + 0.5f) * 32f);
        h.Chunks.UpdateAroundPosition(centre, chunkRadius: 2, evictionRadius: 8);

        h.Population.PopulateAround(centre, radius: 2);

        List<NpcActorProfile> traders = [.. h.Actors.Values.Where(a => a.TraderProfileId is not null && Near(a.HomePos, centre, village.Radius))];
        traders.Should().HaveCount(6, "every village trader building plus the scroll merchant spawns its own trader");
        traders.Select(t => t.ArchetypeId).Should().BeEquivalentTo(
            [
                WorldActorCatalog.VillageMerchant,
                WorldActorCatalog.GeneralTrader,
                WorldActorCatalog.MasterBlacksmith,
                WorldActorCatalog.OreBroker,
                WorldActorCatalog.Provisioner,
                WorldActorCatalog.ScrollMerchant,
            ]);
        traders.Select(t => t.TraderProfileId).Should().BeEquivalentTo(
            [
                TraderProfiles.Merchant,
                TraderProfiles.General,
                TraderProfiles.Blacksmith,
                TraderProfiles.OreBroker,
                TraderProfiles.Provisioner,
                TraderProfiles.ScrollMerchant,
            ]);
        traders.Select(t => t.TraderKey).Distinct().Should().HaveCount(6, "each trader role produces a distinct stable key");
        traders.Select(t => t.HomePos).Distinct().Should().HaveCount(6, "village traders do not collide on the same tile");
        traders.Single(t => t.ArchetypeId == WorldActorCatalog.OreBroker).PatrolRadius.Should().Be(6f);
        traders.Single(t => t.ArchetypeId == WorldActorCatalog.Provisioner).PatrolRadius.Should().Be(6f);
        traders.Single(t => t.ArchetypeId == WorldActorCatalog.ScrollMerchant).PatrolRadius.Should().Be(6f);
    }

    [Fact]
    public void VillageStructures_PlayerDeconstructAndDamage_AreRefused()
    {
        Harness h = new(withVillages: true);
        PointOfInterest village = FindVillage((ProceduralWorldGenerator)h.Chunks.Generator);
        h.Sites.EnsureBuilt(Chunk2D.ToChunkCoord(village.TileX), Chunk2D.ToChunkCoord(village.TileY));
        ConstructionEngine service = WorldConstruction.Engine(h.Chunks, StructureCatalog.LoadEmbedded(), new BuildPermissionTable());
        KeyValuePair<(int X, int Y), StructureTile> wall = h.Chunks.Buildings.PlacedStructures.First(kv => kv.Value.Category == StructureCategory.Wall);
        BuildActor player = new(StructureOwners.ToPlayerOwnerId(77UL), wall.Key.X, wall.Key.Y + 1, ToolTier: 9);

        service.Upkeep.ApplyDeconstructionWork(player, wall.Key.X, wall.Key.Y, 1e9f, new NullSink()).Code.Should().Be(BuildOutcomeCode.ProtectedSettlement);
        service.Rights.JudgeBlow(player, wall.Key.X, wall.Key.Y).Should().Be(BuildOutcomeCode.ProtectedSettlement);
        h.Chunks.Buildings.TryGetStructure(wall.Key.X, wall.Key.Y, out StructureTile after).Should().BeTrue();
        after.CurrentDurability.Should().Be(wall.Value.CurrentDurability);
    }

    private static bool Near(Vector2 a, Vector2 b, float tiles) => Vector2.Distance(a, b) <= tiles * 32f;

    private static PointOfInterest FindVillage(ProceduralWorldGenerator generator)
    {
        for (int ring = 0; ring < 6; ring++)
        {
            for (int sy = -ring; sy <= ring; sy++)
            {
                for (int sx = -ring; sx <= ring; sx++)
                {
                    PointOfInterest poi = generator.Landmarks.GetSite(sx, sy);
                    if (poi.Type == PointOfInterestKind.RiverVillage)
                    {
                        bool hasSmithy = false;
                        foreach (VillagePlot plot in generator.Landmarks.GetLayout(sx, sy).Plots)
                        {
                            hasSmithy |= plot.Role == VillageBuildingRole.Smithy;
                        }

                        if (hasSmithy)
                        {
                            return poi;
                        }
                    }
                }
            }
        }

        throw new System.InvalidOperationException("No river village with a smithy near the origin.");
    }

    private static PointOfInterest FindVillageWithAllTraders(ProceduralWorldGenerator generator)
    {
        for (int ring = 0; ring < 10; ring++)
        {
            for (int sy = -ring; sy <= ring; sy++)
            {
                for (int sx = -ring; sx <= ring; sx++)
                {
                    PointOfInterest poi = generator.Landmarks.GetSite(sx, sy);
                    if (poi.Type != PointOfInterestKind.RiverVillage)
                    {
                        continue;
                    }

                    bool hasStall = false;
                    bool hasStore = false;
                    bool hasSmithy = false;
                    bool hasOreExchange = false;
                    bool hasFoodMarket = false;
                    foreach (VillagePlot plot in generator.Landmarks.GetLayout(sx, sy).Plots)
                    {
                        hasStall |= plot.Role == VillageBuildingRole.Stall;
                        hasStore |= plot.Role == VillageBuildingRole.Store;
                        hasSmithy |= plot.Role == VillageBuildingRole.Smithy;
                        hasOreExchange |= plot.Role == VillageBuildingRole.OreExchange;
                        hasFoodMarket |= plot.Role == VillageBuildingRole.FoodMarket;
                    }

                    if (hasStall && hasStore && hasSmithy && hasOreExchange && hasFoodMarket)
                    {
                        return poi;
                    }
                }
            }
        }

        throw new System.InvalidOperationException("No river village with all five trader buildings near the origin.");
    }

    private static NpcActorProfile Meta() => new(EntityKind.Npc, 3, "Test", 2, new Vector2(64f, 64f), 120f, 50f, 9f, 5f, 10U);

    private sealed class Harness
    {
        public Harness(bool withVillages = false)
        {
            VillageMaterializer? villages = withVillages ? new VillageMaterializer(this.Chunks, TestStructures.Villages, StructureCatalog.LoadEmbedded()) : null;
            this.Sites = new VillageSiteBuilder(this.Chunks, villages, this.Dirty);
            this.Spawner = new VillagerSpawner(
                this.Simulation, this.Actors, new NetworkIds(4000UL), NpcCatalog.Embedded,
                new VillagerRest(this.Simulation, this.Chunks, 32f), 32f, new VillagerBody(7f, NpcLayer, 30));
            this.Population = new VillagePopulation(
                this.Chunks, this.Sites, new VillagerPlacer(this.Chunks, this.Actors, 32f), this.Spawner, 32f);
        }

        public HashSet<long> Dirty { get; } = [];

        public WorldSimulation Simulation { get; } = new();

        public ChunkWorld2D Chunks { get; } = new(new ProceduralWorldGenerator(1337UL), 32f, 0.0008f);

        public Dictionary<ulong, NpcActorProfile> Actors { get; } = new();

        public VillageSiteBuilder Sites { get; }

        public VillagerSpawner Spawner { get; }

        public VillagePopulation Population { get; }
    }

    private sealed class NullSink : IMaterialSink
    {
        public void Add(string itemId, int quantity)
        {
        }
    }
}
