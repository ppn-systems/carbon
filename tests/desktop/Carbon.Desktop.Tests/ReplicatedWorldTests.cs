// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Networking.Session;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;
using Carbon.Maps.Props.Growth;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Characterizes the world inbox that moved from <c>MultiplayerSession.DrainWorldInbox</c>: network threads post, the
/// main thread applies everything in order under the world lock.
/// </summary>
public sealed class ReplicatedWorldTests
{
    private readonly ReplicatedWorld _world = new();
    private readonly RecordingHandler _handler;

    public ReplicatedWorldTests() => _handler = new RecordingHandler(_world);

    [Fact]
    public async Task Drain_EventsPostedFromAnotherThread_AppliesThemInOrderUnderTheLock()
    {
        await Task.Run(() =>
        {
            _world.Post(WorldInboxEvent.ForPropChanged(1, 2, 0.5f, isDestroyed: false, TreeGrowthStage.Mature));
            _world.Post(WorldInboxEvent.ForStructureChanged(3, 4, 7, 1));
            _world.Post(WorldInboxEvent.ForRejoin(new Vector2(5f, 6f), 99UL, 0.01f, "skyhaven", default, "skyhaven"));
        }).ConfigureAwait(true);

        _handler.Calls.Should().BeEmpty("nothing is applied until the main thread drains");

        _world.Drain(_handler);

        _handler.Calls.Should().Equal("prop 1,2", "structure 3,4", "rejoin 99");
        _handler.AllUnderLock.Should().BeTrue("every mutation runs under the world lock");
    }

    [Fact]
    public void Drain_ChunkDeltaWithoutAWorld_OnlyMarksTheChunkDirty()
    {
        _world.Post(WorldInboxEvent.ForChunkDelta(2, -3, new ChunkDelta(2, -3)));

        _world.Drain(_handler);

        _handler.Calls.Should().BeEmpty("there is no chunk world to import into");
        _world.Changed.Whole.Should().Equal((2, -3));
    }

    [Fact]
    public void Drain_ChunkDeltaWithAWorld_ImportsThenNotifiesAndMarksDirty()
    {
        _world.ChunkWorld = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL));
        _world.Post(WorldInboxEvent.ForChunkDelta(0, 0, new ChunkDelta(0, 0)));

        _world.Drain(_handler);

        _handler.Calls.Should().Equal("delta 0,0");
        _world.Changed.Whole.Should().Equal((0, 0));
    }

    [Fact]
    public void DiscardPending_DropsQueuedEvents()
    {
        _world.Post(WorldInboxEvent.ForStructureChanged(3, 4, 7, 1));

        _world.DiscardPending();
        _world.Drain(_handler);

        _handler.Calls.Should().BeEmpty();
    }

    [Fact]
    public void Drain_StaleChunkDeltaFromPreviousGeneration_IsIgnored()
    {
        _world.ChunkWorld = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL));
        int skyhavenGeneration = _world.AdvanceGeneration();
        _world.Post(WorldInboxEvent.ForChunkDelta(0, 0, new ChunkDelta(0, 0), skyhavenGeneration));

        int overworldGeneration = _world.AdvanceGeneration();
        _world.Post(WorldInboxEvent.ForChunkDelta(1, 0, new ChunkDelta(1, 0), overworldGeneration));

        _world.Drain(_handler);

        _handler.Calls.Should().Equal("delta 1,0");
        _world.Changed.Whole.Should().Equal((1, 0));
    }

    private sealed class RecordingHandler(ReplicatedWorld world) : IWorldInboxSink
    {
        public List<string> Calls { get; } = [];

        public bool AllUnderLock { get; private set; } = true;

        public void RebuildWorldForRejoin(in WorldInboxEvent evt) => this.Record($"rejoin {evt.WorldSeed}");

        public void OnChunkDeltaImportedLocked(ChunkDelta delta) => this.Record($"delta {delta.ChunkX},{delta.ChunkY}");

        public void ImportRefreshedChunkLocked(ChunkDelta delta) => this.Record($"refresh {delta.ChunkX},{delta.ChunkY}");

        public void ApplyMapPropChanged(int tileX, int tileY, float durability, bool isDestroyed, TreeGrowthStage stage) => this.Record($"prop {tileX},{tileY}");

        public void ApplyMapStructureChanged(int tileX, int tileY, byte structureType, byte doorState, bool isDamaged, bool noRoof) => this.Record($"structure {tileX},{tileY}");

        public void ApplyConstructionMarker(ConstructionMarker marker) => this.Record("marker");

        public void ApplyZoneTransfer(in WorldInboxEvent evt) => this.Record("zone");

        private void Record(string call)
        {
            this.AllUnderLock &= world.Gate.IsHeldByCurrentThread;
            this.Calls.Add(call);
        }
    }
}
