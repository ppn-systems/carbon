// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.AI.States;
using Carbon.AI.Systems;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Core;
using Carbon.Contracts.Entities.Presence;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What the server's features cost over a long run (prompt 95).</summary>
public sealed class ServerFeatureCostTests
{
    [Fact]
    public void Villager_InAChunkThatIsNotLoaded_SamplesNoTerrainAndWalksOnceItLoads()
    {
        CountingGenerator generator = new(new ProceduralWorldGenerator(1337UL));
        ChunkWorld2D chunks = new(generator, 32f, 0.0008f);
        WorldSimulation simulation = new(30) { WorldPhysics = chunks.Physics };
        simulation.RegisterSystem(new AiBehaviorSystem(new UnhinderedBody()));
        Dictionary<ulong, NpcActorProfile> actors = [];
        VillagerRest rest = new(simulation, chunks, 32f);
        VillagerSpawner spawner = new(simulation, actors, new NetworkIds(100UL), NpcCatalog.Embedded, rest, 32f, new VillagerBody(7f, 4U, 30));
        Vector2 home = chunks.SpawnWorldPosition;
        _ = spawner.Spawn(new NpcActorProfile(EntityKind.Npc, 1, "Villager", 1, home, 100f, 70f, 7f, 0f, 0U, PatrolRadius: 64f));
        simulation.TryGetEntityByNetworkId(actors.Keys.Single(), out Entity villager).Should().BeTrue();
        generator.Samples = 0;

        Step(300, 1UL);

        generator.Samples.Should().Be(0);
        simulation.Entities.GetTransform(villager).Position.Should().Be(home);

        chunks.UpdateAroundPosition(home, chunkRadius: 2, evictionRadius: 8);
        Step(900, 301UL); // longer than the first rest, so it has set off

        simulation.Entities.HasComponent<Dormant>(villager).Should().BeFalse();
        simulation.Entities.GetTransform(villager).Position.Should().NotBe(home, "it patrols again");

        void Step(int ticks, ulong first)
        {
            for (ulong tick = first; tick < first + (ulong)ticks; tick++)
            {
                rest.RestUnloaded();
                simulation.Tick(new FixedTickArgs(tick, 1f / 30f, tick / 30f));
            }
        }
    }

    // Every tile read that does not come from a loaded chunk or a delta ends here.
    private sealed class CountingGenerator(ProceduralWorldGenerator inner) : IWorldGenerator
    {
        public int Samples { get; set; }

        public ulong Seed => inner.Seed;

        public WorldGenerationConfig Settings => inner.Settings;

        public Carbon.Maps.Building.Structures.StructureCatalog Structures => inner.Structures;

        public PointOfInterestResolver? Landmarks => inner.Landmarks;

        public Carbon.Maps.Landmarks.CaveEntranceResolver? Caves => inner.Caves;

        public Carbon.Contracts.Maps.Building.StructureKind CavePortalKind => inner.CavePortalKind;

        public (int X, int Y) SpawnTile => inner.SpawnTile;

        public void PopulateChunk(Chunk2D chunk, int chunkX, int chunkY, float? frequency = null, float? tileSize = null) =>
            inner.PopulateChunk(chunk, chunkX, chunkY, frequency, tileSize);

        public void PrewarmHydrology(int worldTileX, int worldTileY, int radiusTiles, ulong stream = 0) =>
            inner.PrewarmHydrology(worldTileX, worldTileY, radiusTiles, stream);

        public void ReleaseStream(ulong stream) => inner.ReleaseStream(stream);

        public MapTile SampleTile(int worldX, int worldY, float? frequency = null)
        {
            this.Samples++;
            return inner.SampleTile(worldX, worldY, frequency);
        }

        public MapTile SampleTile(int worldX, int worldY) => this.SampleTile(worldX, worldY, null);
    }

    // A villager has no statuses and no attacks: nothing holds it.
    private sealed class UnhinderedBody : IAiBody
    {
        public bool IsHeld(EntityRegistry entities, Entity actor) => false;

        public bool IsWindingUp(EntityRegistry entities, Entity actor) => false;

        public float MoveSpeedScale(EntityRegistry entities, Entity actor) => 1f;

        public void StartFleeing(WorldSimulation world, Entity actor)
        {
        }
    }
}
