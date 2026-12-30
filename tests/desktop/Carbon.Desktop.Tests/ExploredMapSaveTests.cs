// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The explored map is saved from a snapshot: equal when loaded back, and without copying the map on the frame.</summary>
public sealed class ExploredMapSaveTests : IDisposable
{
    private const ulong Seed = 1337UL;

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "carbon-map-" + Guid.NewGuid().ToString("N"));
    private readonly ChunkWorld2D _world = new(new ProceduralWorldGenerator(Seed));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public async Task TrySave_MapChangesWhileTheSaveRuns_WritesTheMapAsItWasWhenTheSaveStarted()
    {
        ExploredMap archive = this.Explore();
        byte[] before = Pixels(archive, 0, 0);
        byte[] changedPixels;

        lock (archive.FileWriteGate)
        {
            archive.TrySave();
            this.PaveChunkZero();
            archive.Chunks.Invalidate(0, 0);
            archive.RecordAroundPlayer(_world, null, Vector2.Zero, 0f, exploreRadiusChunks: 1);
            changedPixels = Pixels(archive, 0, 0);
        }

        archive.PendingSave.Should().NotBeNull();
        await Eventually.CompletesAsync(archive.PendingSave!, "the save of the explored map ends");

        changedPixels.Should().NotEqual(before);
        ExploredMap saved = this.Load();
        saved.Chunks.Count.Should().Be(9);
        Pixels(saved, 0, 0).Should().Equal(before);

        archive.TrySave(force: true);
        Pixels(this.Load(), 0, 0).Should().Equal(changedPixels);
    }

    [Fact]
    public void TrySave_SavedAndLoaded_HoldsEveryChunk()
    {
        ExploredMap archive = this.Explore();

        archive.TrySave(force: true);
        ExploredMap loaded = this.Load();

        loaded.Chunks.Count.Should().Be(9);
        for (int cy = -1; cy <= 1; cy++)
        {
            for (int cx = -1; cx <= 1; cx++)
            {
                loaded.Chunks.TryGetSnapshot(cx, cy, out ExploredChunkSnapshot? snapshot).Should().BeTrue();
                archive.Chunks.TryGetSnapshot(cx, cy, out ExploredChunkSnapshot? original).Should().BeTrue();
                snapshot!.RgbaPixels.Should().Equal(original!.RgbaPixels);
                snapshot.Biomes.Should().Equal(original.Biomes);
            }
        }
    }

    [Fact]
    public async Task TrySave_AfterTheFirstSave_DoesNotCopyTheMapOnTheCallingThread()
    {
        ExploredMap archive = this.Explore();
        // The smallest of several saves: one of them may also grow a thread-pool queue.
        archive.Way.TrackPin(0);
        archive.TrySave();
        await Eventually.CompletesAsync(archive.PendingSave!, "the save of the explored map ends");
        AllocationResult? quietest = null;
        for (int i = 0; i < 5; i++)
        {
            archive.Way.TrackPin(0);
            AllocationWindow window = AllocationProbe.Start();
            archive.TrySave();
            quietest = AllocationProbe.Quieter(quietest, window.Stop(1));
            await Eventually.CompletesAsync(archive.PendingSave!, "the save of the explored map ends");
        }

        quietest!.Value.Bytes.Should().BeLessThan(2048, "nine chunks are 46 KB; the frame only takes references to them");
    }

    [Fact]
    public void RecordAroundPlayer_ChunkWhoseNeighboursStillStream_WaitsForThem()
    {
        _world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 4);
        ExploredMap archive = new(string.Empty);
        archive.BindWorld(Seed, "Aria");

        archive.RecordAroundPlayer(_world, null, Vector2.Zero, 0f, exploreRadiusChunks: 1);
        int early = archive.Chunks.Count;
        _world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 2, evictionRadius: 4);
        archive.RecordAroundPlayer(_world, null, Vector2.Zero, 0f, exploreRadiusChunks: 1);

        early.Should().Be(1, "only the player's chunk has all four neighbours");
        archive.Chunks.Count.Should().Be(9);
    }

    [Fact]
    public async Task BindWorld_WorkerIsHeldBack_ReturnsBeforeTheMapIsWrittenOrRead()
    {
        this.Explore().TrySave(force: true);
        ExploredMap archive = this.Explore();
        archive.Way.TrackPin(0);
        Task journey;
        lock (archive.FileWriteGate)
        {
            archive.BindWorld(Seed + 1, "Aria");
            archive.BindWorld(Seed, "Aria");

            journey = archive.PendingLoad!;
            journey.IsCompleted.Should().BeFalse();
            archive.Chunks.Count.Should().Be(0, "the map of the new world is not read yet");
        }

        await Eventually.CompletesAsync(journey, "the journey ends");
        archive.RecordAroundPlayer(_world, null, new Vector2(100_000f, 100_000f), 0f, exploreRadiusChunks: 1);

        archive.PendingLoad.Should().BeNull();
        archive.Chunks.Count.Should().Be(9);
    }

    [Fact]
    public void BindWorld_TwoQuickJourneys_KeepsEveryMapAsItWasLeft()
    {
        ExploredMap archive = this.Explore();
        byte[] first = Pixels(archive, 0, 0);
        archive.BindWorld(Seed, "Aria", "other");
        archive.TakeLoadedMap(wait: true);
        archive.RecordAroundPlayer(_world, null, Vector2.Zero, 0f, exploreRadiusChunks: 1);

        // Back and away again before either map is read.
        archive.BindWorld(Seed, "Aria");
        archive.BindWorld(Seed, "Aria", "other");
        archive.BindWorld(Seed, "Aria");
        archive.TakeLoadedMap(wait: true);

        archive.Chunks.Count.Should().Be(9);
        Pixels(archive, 0, 0).Should().Equal(first);
    }

    [Fact]
    public void BindWorld_LeftBeforeTheMapIsRead_AddsWhatWasSeenToTheSavedMap()
    {
        ExploredMap earlier = this.Explore();
        earlier.Pins.Add(1f, 2f, MapPinIconKind.Home, "Home");
        earlier.TrySave(force: true);

        ExploredMap archive = new(_directory);
        lock (archive.FileWriteGate)
        {
            archive.BindWorld(Seed, "Aria");
            archive.Pins.Add(3f, 4f, MapPinIconKind.Star, "Seen");
            archive.BindWorld(Seed, "Aria", "other");
        }

        // Quitting right after the journey waits for what was left behind.
        archive.TrySave(force: true);
        ExploredMap saved = this.Load();

        saved.Chunks.Count.Should().Be(9);
        saved.Pins.All.Select(p => p.Name).Should().Equal("Home", "Seen");
        saved.Pins.Find(saved.Way.ActivePinId)!.Name.Should().Be("Seen");
    }

    private static byte[] Pixels(ExploredMap archive, int chunkX, int chunkY)
    {
        archive.Chunks.TryGetSnapshot(chunkX, chunkY, out ExploredChunkSnapshot? snapshot).Should().BeTrue();
        return [.. snapshot!.RgbaPixels];
    }

    private ExploredMap Explore()
    {
        _world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 2, evictionRadius: 4);
        ExploredMap archive = new(_directory);
        archive.BindWorld(Seed, "Aria");
        archive.TakeLoadedMap(wait: true);
        archive.RecordAroundPlayer(_world, null, Vector2.Zero, 0f, exploreRadiusChunks: 1);
        return archive;
    }

    private ExploredMap Load()
    {
        ExploredMap archive = new(_directory);
        archive.BindWorld(Seed, "Aria");
        archive.TakeLoadedMap(wait: true);
        return archive;
    }

    private void PaveChunkZero()
    {
        for (int y = 4; y < 12; y++)
        {
            for (int x = 4; x < 12; x++)
            {
                _world.Buildings.ForcePlaceStructure(x, y, Carbon.Contracts.Maps.Building.StructureKind.WoodWall);
            }
        }
    }
}
