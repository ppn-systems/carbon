// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.World.Construction;
using Carbon.App.Networking.Configuration;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Core.Transport;
using Carbon.App.Networking.Session;
using Carbon.Contracts.Common.Worlds;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What one frame takes in of chunk changes (prompt 400): so many, the player's chunk and its neighbours first, the news
/// of one chunk in the order it came, everything before a move of the world, and all of it when a world is entered.
/// </summary>
public sealed class WorldInboxBudgetTests
{
    private readonly ReplicatedWorld _world = new();
    private readonly Recorder _taken = new();

    // With a chunk world every change that is taken in reaches the recorder.
    public WorldInboxBudgetTests() => _world.ChunkWorld = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL));

    [Fact]
    public void Drain_BurstOfChunkChanges_SpreadsThemOverFramesNearestFirst()
    {
        this.PostChanges((12, 10), (10, 10), (13, 13), (11, 9), (10, 8));

        this.Frame((10, 10)).Should().Equal("delta 10,10", "delta 11,9");
        this.Frame((10, 10)).Should().Equal("delta 12,10", "delta 10,8");
        this.Frame((10, 10)).Should().Equal("delta 13,13");
        this.Frame((10, 10)).Should().BeEmpty();
    }

    [Fact]
    public void Drain_NewsOfAChunkWhoseChangeWaits_WaitsBehindIt()
    {
        this.PostChanges((5, 5), (0, 0), (1, 0));
        _world.Post(WorldInboxEvent.ForPropChanged((5 * 32) + 1, (5 * 32) + 2, 1f, isDestroyed: false, TreeGrowthStage.Mature));
        _world.Post(WorldInboxEvent.ForStructureChanged(3, 4, 7, 1));
        _world.Post(WorldInboxEvent.ForStructureChanged((5 * 32) + 3, (5 * 32) + 4, 7, 1));
        _world.Post(WorldInboxEvent.ForChunkAnswered(5, 5));

        this.Frame((0, 0)).Should().Equal("delta 0,0", "delta 1,0", "structure 3,4");
        this.Frame((0, 0)).Should().Equal("delta 5,5", "prop 161,162", "structure 163,164");
    }

    [Fact]
    public void Drain_AChunkNotYetAnswered_IsNotToldOfBeforeItsChange()
    {
        this.PostChanges((0, 0), (1, 0), (4, 4));
        _world.Post(WorldInboxEvent.ForChunkAnswered(4, 4));

        _ = this.Frame((0, 0));
        bool before = _world.ChunkWorld!.Told.Has(4, 4);
        _ = this.Frame((0, 0));

        before.Should().BeFalse();
        _world.ChunkWorld.Told.Has(4, 4).Should().BeTrue();
    }

    [Fact]
    public void Drain_TwoChangesOfOneChunkPastTheBound_TakesThemInOrder()
    {
        ChunkDelta first = new(3, 0);
        ChunkDelta second = new(3, 0);
        second.RestoreRevision(2U);
        this.PostChanges((0, 0));
        _world.Post(WorldInboxEvent.ForChunkDelta(3, 0, first));
        _world.Post(WorldInboxEvent.ForChunkDelta(3, 0, second));

        _ = this.Frame((0, 0));
        _taken.Deltas.Last().Should().BeSameAs(first);
        _ = this.Frame((0, 0));
        _taken.Deltas.Last().Should().BeSameAs(second);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Drain_AMoveOfTheWorld_TakesAllThatCameBeforeIt(bool transfer)
    {
        this.PostChanges((0, 0), (1, 0), (2, 0), (3, 0));
        _world.Post(transfer
            ? WorldInboxEvent.ForZoneTransfer(1UL, "meadow", WorldKind.Overworld, "procedural", 1UL, 0.01f, Vector2.Zero)
            : WorldInboxEvent.ForRejoin(Vector2.Zero, 1UL, 0.01f, "meadow", WorldKind.Overworld, "procedural"));
        this.PostChanges((4, 0), (5, 0), (6, 0));

        this.Frame((0, 0)).Should().Equal(
            "delta 0,0", "delta 1,0", "delta 2,0", "delta 3,0", transfer ? "zone" : "rejoin", "delta 4,0", "delta 5,0");
        this.Frame((0, 0)).Should().Equal("delta 6,0");
    }

    [Fact]
    public void Drain_ChangesOfAWorldLeft_CostNothingOfTheBound()
    {
        int left = _world.AdvanceGeneration();
        _ = _world.AdvanceGeneration();
        _world.Post(WorldInboxEvent.ForChunkDelta(0, 0, new ChunkDelta(0, 0), left));
        _world.Post(WorldInboxEvent.ForChunkDelta(1, 0, new ChunkDelta(1, 0), left));
        this.PostChanges((2, 0), (3, 0));

        this.Frame((0, 0)).Should().Equal("delta 2,0", "delta 3,0");
    }

    [Fact]
    public void DiscardPending_DropsWhatWaitsAsWell()
    {
        this.PostChanges((0, 0), (1, 0), (2, 0));
        _ = this.Frame((0, 0));

        _world.DiscardPending();

        this.Frame((0, 0)).Should().BeEmpty();
    }

    [Fact]
    public void Drain_AfterAWorldWasBuiltAroundThePlayer_TakesEverythingOnce()
    {
        lock (_world.Gate)
        {
            _world.TakeAllNextLocked();
        }

        this.PostChanges((0, 0), (1, 0), (2, 0), (3, 0));
        this.Frame((0, 0)).Should().HaveCount(4);

        this.PostChanges((0, 0), (1, 0), (2, 0), (3, 0));
        this.Frame((0, 0)).Should().HaveCount(InboxBacklog.ChunkChangesPerFrame);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Drain_BeforeTheAnswersAfterABuild_KeepsTheTakeAllForThem(bool pushed)
    {
        lock (_world.Gate)
        {
            _world.TakeAllNextLocked();
        }

        if (pushed)
        {
            _world.Post(WorldInboxEvent.ForStructureChanged(3, 4, 7, 1));
        }

        _ = this.Frame((0, 0));
        this.PostChanges((0, 0), (1, 0), (2, 0), (3, 0));

        this.Frame((0, 0)).Should().HaveCount(4);
    }

    [Fact]
    public async System.Threading.Tasks.Task Drain_TheFrameThatBuildsAZone_HasEveryChangeThatCame()
    {
        string cache = Path.Combine(Path.GetTempPath(), $"carbon-inbox-{Guid.NewGuid():N}");
        MultiplayerSession session = new(new ServerOptions(), new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ConfigCacheDirectory = cache }, new ManualClock());
        try
        {
            session.Feature<GameConfigSession>().Apply(SyncedStructureCatalogTests.Catalog(1, SyncedStructureCatalogTests.ShippedJson()));
            session.Parts.Core.Avatar.NetworkId = 1UL;
            ReplicatedWorld world = session.ReplicatedWorld;
            world.Post(WorldInboxEvent.ForRejoin(Vector2.Zero, 1337UL, 0.01f, "meadow", WorldKind.Overworld, "procedural"));
            (int X, int Y)[] chunks = [(0, 0), (1, 0), (0, 1), (2, 2), (-2, -2)];
            foreach ((int x, int y) in chunks)
            {
                world.Post(WorldInboxEvent.ForChunkDelta(x, y, new ChunkDelta(x, y)));
            }

            // The rejoin builds the zone in this frame, and what has come for it goes in before it is drawn.
            world.Drain(session.Parts.Scene.Inbox);

            foreach ((int x, int y) in chunks)
            {
                world.ChunkWorld!.TryGetDelta(x, y, out _).Should().BeTrue($"the change of {x}, {y} has come");
            }
        }
        finally
        {
            await session.DisposeAsync().ConfigureAwait(true);
            if (Directory.Exists(cache))
            {
                Directory.Delete(cache, recursive: true);
            }
        }
    }

    private void PostChanges(params (int X, int Y)[] chunks)
    {
        foreach ((int x, int y) in chunks)
        {
            _world.Post(WorldInboxEvent.ForChunkDelta(x, y, new ChunkDelta(x, y)));
        }
    }

    // What one frame applied, in order.
    private List<string> Frame((int X, int Y) centre)
    {
        _taken.Calls.Clear();
        _world.Drain(_taken, centre);
        return [.. _taken.Calls];
    }

    private sealed class Recorder : IWorldInboxSink
    {
        public List<string> Calls { get; } = [];

        public List<ChunkDelta> Deltas { get; } = [];

        public void RebuildWorldForRejoin(in WorldInboxEvent evt) => this.Calls.Add("rejoin");

        public void OnChunkDeltaImportedLocked(ChunkDelta delta)
        {
            this.Deltas.Add(delta);
            this.Calls.Add($"delta {delta.ChunkX},{delta.ChunkY}");
        }

        public void ImportRefreshedChunkLocked(ChunkDelta delta) => this.Calls.Add($"refresh {delta.ChunkX},{delta.ChunkY}");

        public void ApplyMapPropChanged(in WorldInboxEvent evt) => this.Calls.Add($"prop {evt.TileX},{evt.TileY}");

        public void ApplyMapStructureChanged(in WorldInboxEvent evt) => this.Calls.Add($"structure {evt.TileX},{evt.TileY}");

        public void ApplyConstructionMarker(ConstructionMarker marker) => this.Calls.Add("marker");

        public void ApplyZoneTransfer(in WorldInboxEvent evt) => this.Calls.Add("zone");
    }
}
