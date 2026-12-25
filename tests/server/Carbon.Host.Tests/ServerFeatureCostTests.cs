// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using System;
using Carbon.Abstractions.Persistence;
using Carbon.AI.Systems;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using NSubstitute;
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
        WorldSimulation simulation = new(30) { WorldPhysics = chunks };
        simulation.RegisterSystem(new AiBehaviorSystem(new UnhinderedBody()));
        Dictionary<ulong, NpcActorProfile> actors = [];
        ulong nextId = 100UL;
        SettlementNpcSpawner spawner = new(simulation, chunks, actors, () => ++nextId, 32f, 7f, 4U);
        Vector2 home = chunks.SpawnWorldPosition;
        _ = spawner.SpawnActor(new NpcActorProfile(EntityKind.Npc, 1, "Villager", 1, home, 100f, 70f, 7f, 0f, 0U, PatrolRadius: 64f));
        simulation.TryGetEntityByNetworkId(actors.Keys.Single(), out Entity villager).Should().BeTrue();
        generator.Samples = 0;

        Step(300, 1UL);

        generator.Samples.Should().Be(0);
        simulation.Entities.GetTransform(villager).Position.Should().Be(home);

        chunks.UpdateAroundPosition(home, chunkRadius: 2, evictionRadius: 8);
        Step(300, 301UL);

        simulation.Entities.HasComponent<Dormant>(villager).Should().BeFalse();
        simulation.Entities.GetTransform(villager).Position.Should().NotBe(home, "it patrols again");

        void Step(int ticks, ulong first)
        {
            for (ulong tick = first; tick < first + (ulong)ticks; tick++)
            {
                spawner.RestUnloadedVillagers();
                simulation.Tick(new FixedTickArgs(tick, 1f / 30f, tick / 30f));
            }
        }
    }

    [Fact]
    public async Task InitializeAllFromStore_ReadsTheChunkRowsOnceForEveryWorld()
    {
        IChunkDeltaStore chunks = Substitute.For<IChunkDeltaStore>();
        chunks.LoadAllAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<ChunkDeltaRecord>>([]));
        WorldDirectory directory = new(Carbon.Maps.Worlds.WorldTemplateCatalog.LoadEmbedded(), _ => new AuthoritativeWorldDependencies
        {
            RiftStore = new InMemoryRiftStore(),
            WorldSeed = 1337UL,
            TileSize = 32f,
            Frequency = 0.0008f,
            TickRate = 30,
            ChunkDeltaStore = chunks,
            CharacterStore = Substitute.For<ICharacterStore>(),
            OutboundSink = new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink(),
            Entropy = TestGameplayEntropy.Create(1337UL),
        });

        await directory.InitializeAllFromStoreAsync().ConfigureAwait(true);

        _ = await chunks.Received(1).LoadAllAsync(Arg.Any<CancellationToken>()).ConfigureAwait(true);
    }

    [Fact]
    public async Task Flush_WhenTheCodexWriteFailsAfterItsPlayerLeft_WritesItWithTheNextFlush()
    {
        // The flush runs beside the tick, so a player can leave while their row is being written.
        TaskCompletionSource write = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ICodexStore codex = Substitute.For<ICodexStore>();
        codex.UpsertAsync(Arg.Any<CharacterCodexRecord>(), Arg.Any<CancellationToken>()).Returns(write.Task, Task.CompletedTask);
        AuthoritativeWorld world = new(new AuthoritativeWorldDependencies
        {
            WorldSeed = 1337UL,
            TileSize = 32f,
            Frequency = 0.0008f,
            TickRate = 30,
            ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
            CharacterStore = Substitute.For<ICharacterStore>(),
            CodexStore = codex,
            OutboundSink = new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink(),
            Entropy = TestGameplayEntropy.Create(1337UL),
        });
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        CharacterRecord hero = new(
            Guid.NewGuid(), Guid.NewGuid(), "Reader", 100UL, default, spawn.X, spawn.Y, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch,
            Class: Carbon.Contracts.Identity.HeroArchetypeClass.Vanguard);
        world.TryEnterWorld(7UL, hero).Status.Should().Be(OpStatus.Ok);
        await world.WaitForCodexHydrationAsync().ConfigureAwait(true);
        world.StepFixedTick();

        Task flush = world.FlushDirtyPersistenceAsync();
        world.LeaveWorld(7UL).Should().BeTrue();
        write.SetException(new System.IO.IOException("disk full"));
        await flush.ConfigureAwait(true);
        await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        await codex.Received(2).UpsertAsync(Arg.Is<CharacterCodexRecord>(r => r.CharacterId == hero.Id), Arg.Any<CancellationToken>()).ConfigureAwait(true);
    }

    // Every tile read that does not come from a loaded chunk or a delta ends here.
    private sealed class CountingGenerator(ProceduralWorldGenerator inner) : IWorldGenerator
    {
        public int Samples { get; set; }

        public ulong Seed => inner.Seed;

        public WorldGenerationConfig Settings => inner.Settings;

        public Carbon.Maps.Building.Structures.StructureCatalog Structures => inner.Structures;

        public PointOfInterestResolver? Landmarks => inner.Landmarks;

        public Carbon.Maps.Caverns.CaveEntranceResolver? Caves => inner.Caves;

        public Carbon.Maps.Building.Structures.StructureKind CavePortalKind => inner.CavePortalKind;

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
