// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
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
        ExploredMapArchive archive = this.Explore();
        byte[] before = Pixels(archive, 0, 0);
        byte[] changedPixels;

        lock (archive.FileWriteGate)
        {
            archive.TrySave();
            this.PaveChunkZero();
            archive.InvalidateChunk(0, 0);
            archive.RecordAroundPlayer(_world, null, Vector2.Zero, 0f, exploreRadiusChunks: 1);
            changedPixels = Pixels(archive, 0, 0);
        }

        archive.PendingSave.Should().NotBeNull();
        await archive.PendingSave!.WaitAsync(TimeSpan.FromSeconds(10));

        changedPixels.Should().NotEqual(before);
        ExploredMapArchive saved = this.Load();
        saved.ExploredChunkCount.Should().Be(9);
        Pixels(saved, 0, 0).Should().Equal(before);

        archive.TrySave(force: true);
        Pixels(this.Load(), 0, 0).Should().Equal(changedPixels);
    }

    [Fact]
    public void TrySave_SavedAndLoaded_HoldsEveryChunk()
    {
        ExploredMapArchive archive = this.Explore();

        archive.TrySave(force: true);
        ExploredMapArchive loaded = this.Load();

        loaded.ExploredChunkCount.Should().Be(9);
        for (int cy = -1; cy <= 1; cy++)
        {
            for (int cx = -1; cx <= 1; cx++)
            {
                loaded.TryGetChunkSnapshot(cx, cy, out ExploredChunkSnapshot? snapshot).Should().BeTrue();
                archive.TryGetChunkSnapshot(cx, cy, out ExploredChunkSnapshot? original).Should().BeTrue();
                snapshot!.RgbaPixels.Should().Equal(original!.RgbaPixels);
                snapshot.Biomes.Should().Equal(original.Biomes);
            }
        }
    }

    [Fact]
    public async Task TrySave_AfterTheFirstSave_DoesNotCopyTheMapOnTheCallingThread()
    {
        ExploredMapArchive archive = this.Explore();
        // The smallest of several saves: one of them may also grow a thread-pool queue.
        long smallest = long.MaxValue;
        for (int i = 0; i < 5; i++)
        {
            archive.SetActivePin(0);
            long before = GC.GetAllocatedBytesForCurrentThread();
            archive.TrySave();
            smallest = Math.Min(smallest, GC.GetAllocatedBytesForCurrentThread() - before);
            await archive.PendingSave!.WaitAsync(TimeSpan.FromSeconds(10));
        }

        smallest.Should().BeLessThan(2048, "nine chunks are 46 KB; the frame only takes references to them");
    }

    [Fact]
    public void RecordAroundPlayer_ChunkWhoseNeighboursStillStream_WaitsForThem()
    {
        _world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 4);
        ExploredMapArchive archive = new(string.Empty);
        archive.BindWorld(Seed, "Aria");

        archive.RecordAroundPlayer(_world, null, Vector2.Zero, 0f, exploreRadiusChunks: 1);
        int early = archive.ExploredChunkCount;
        _world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 2, evictionRadius: 4);
        archive.RecordAroundPlayer(_world, null, Vector2.Zero, 0f, exploreRadiusChunks: 1);

        early.Should().Be(1, "only the player's chunk has all four neighbours");
        archive.ExploredChunkCount.Should().Be(9);
    }

    private static byte[] Pixels(ExploredMapArchive archive, int chunkX, int chunkY)
    {
        archive.TryGetChunkSnapshot(chunkX, chunkY, out ExploredChunkSnapshot? snapshot).Should().BeTrue();
        return [.. snapshot!.RgbaPixels];
    }

    private ExploredMapArchive Explore()
    {
        _world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 2, evictionRadius: 4);
        ExploredMapArchive archive = new(_directory);
        archive.BindWorld(Seed, "Aria");
        archive.RecordAroundPlayer(_world, null, Vector2.Zero, 0f, exploreRadiusChunks: 1);
        return archive;
    }

    private ExploredMapArchive Load()
    {
        ExploredMapArchive archive = new(_directory);
        archive.BindWorld(Seed, "Aria");
        return archive;
    }

    private void PaveChunkZero()
    {
        for (int y = 4; y < 12; y++)
        {
            for (int x = 4; x < 12; x++)
            {
                _world.Buildings.ForcePlaceStructure(x, y, Carbon.Maps.Building.Structures.StructureKind.WoodWall);
            }
        }
    }
}
