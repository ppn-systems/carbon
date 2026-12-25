// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the explored map does with its file, its saves, its arrivals and a chunk that changes under it.</summary>
public sealed class ExploredMapBehaviourTests : IDisposable
{
    private const ulong Seed = 1337UL;
    private const float Tile = 32f;

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "carbon-behave-" + Guid.NewGuid().ToString("N"));
    private readonly ChunkWorld2D _world = new(new ProceduralWorldGenerator(Seed));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Theory]
    [InlineData("overworld", "Aria", "", "overworld_0000000000000539_g1_Aria.cmap")]
    [InlineData("overworld", "Aria", "server:Alpha.Example:57207", "overworld_0000000000000539_g1_Aria@server_3a_41lpha_2e_45xample_3a57207.cmap")]
    [InlineData("over world", " ../Ar ia!? ", "", "over_world_0000000000000539_g1____Ar_ia__.cmap")]
    [InlineData("overworld", "abcdefghijklmnopqrstuvwxyz0123456789", "", "overworld_0000000000000539_g1_abcdefghijklmnopqrstuvwxyz012345.cmap")]
    [InlineData(null, null, "", "overworld_0000000000000539_g1_default.cmap")]
    public void TrySave_NamesTheFileFromWorldSeedCharacterAndPlace(string? worldId, string? character, string place, string expected)
    {
        this.SavePin(worldId, character, place);

        Path.GetFileName(Directory.GetFiles(_directory).Single()).Should().Be(expected);
    }

    [Fact]
    public void TrySave_VeryLongPlace_KeepsTheStartOfTheNameAndAHashOfTheWhole()
    {
        this.SavePin("overworld", "Aria", $"server:{new string('a', 250)}:1");

        Path.GetFileName(Directory.GetFiles(_directory).Single()).Should().Be(
            "overworld_0000000000000539_g1_Aria@server_3a" + new string('a', 55) + "_17afc289fe5e970217e5c0891e3d6299.cmap");
    }

    [Fact]
    public void BindWorld_LeftBeforeTheSavedMapArrived_KeepsTheChunksAndPinsOfBothParts()
    {
        ExploredMap earlier = this.Bound(_directory);
        this.Record(earlier, Vector2.Zero);
        _ = earlier.Pins.Add(1f, 2f, MapPinIconKind.Home, "Saved");
        earlier.TrySave(force: true);

        Vector2 far = new(40f * Tile * 10f, 0f);
        ExploredMap archive = new(_directory);
        lock (archive.FileWriteGate)
        {
            archive.BindWorld(Seed, "Aria");
            this.Record(archive, far);
            _ = archive.Pins.Add(3f, 4f, MapPinIconKind.Star, "Seen");
            archive.BindWorld(Seed, "Aria", "other");
        }

        archive.TrySave(force: true);

        ExploredMap saved = this.Bound(_directory);
        saved.Chunks.Count.Should().Be(18);
        saved.Pins.All.Select(p => p.Name).Should().Equal("Saved", "Seen");
    }

    [Fact]
    public async Task TrySave_WhileASaveRuns_WaitsForItAndSavesOnTheNextTurn()
    {
        ExploredMap archive = this.Bound(_directory);
        _ = archive.Pins.Add(1f, 2f, MapPinIconKind.Home, "First");
        Task first;
        lock (archive.FileWriteGate)
        {
            archive.TrySave();
            first = archive.PendingSave!;
            _ = archive.Pins.Add(3f, 4f, MapPinIconKind.Home, "Second");
            archive.TrySave();
            archive.PendingSave.Should().BeSameAs(first, "one save runs at a time");
        }

        await first.WaitAsync(TimeSpan.FromSeconds(10));
        archive.TrySave();
        archive.PendingSave.Should().NotBeSameAs(first);
        await archive.PendingSave!.WaitAsync(TimeSpan.FromSeconds(10));

        this.Bound(_directory).Pins.All.Select(p => p.Name).Should().Equal("First", "Second");
    }

    [Fact]
    public void RecordAroundPlayer_ExploredChunks_AreSavedOnlyAfterEightSeconds()
    {
        ExploredMap archive = this.Bound(_directory);
        this.Record(archive, Vector2.Zero);

        archive.RecordAroundPlayer(_world, null, Vector2.Zero, 7.9f, exploreRadiusChunks: 1);
        archive.PendingSave.Should().BeNull();
        archive.RecordAroundPlayer(_world, null, Vector2.Zero, 0.2f, exploreRadiusChunks: 1);
        archive.PendingSave.Should().NotBeNull();
    }

    [Fact]
    public void RecordAroundPlayer_AChangedPin_IsSavedAtOnce()
    {
        ExploredMap archive = this.Bound(_directory);
        _ = archive.Pins.Add(1f, 2f, MapPinIconKind.Home, "Now");

        archive.RecordAroundPlayer(_world, null, Vector2.Zero, 0f, exploreRadiusChunks: 1);

        archive.PendingSave.Should().NotBeNull();
    }

    [Fact]
    public void CheckArrival_AtTheTrackedDeathMark_ClearsIt()
    {
        ExploredMap archive = this.Bound(string.Empty);
        archive.Way.RecordDeath(new Vector2(10f, 20f) * Tile, Tile);
        archive.Way.TrackDeath(true);

        archive.Way.CheckArrival(new Vector2(16f, 20f) * Tile, Tile, 5f, out string label).Should().BeFalse();
        label.Should().BeEmpty();
        archive.Way.CheckArrival(new Vector2(14f, 20f) * Tile, Tile, 5f, out label).Should().BeTrue();

        label.Should().NotBeEmpty();
        archive.Way.LastDeathTile.Should().BeNull();
        archive.Way.TryGetTarget(out _).Should().BeFalse();
    }

    [Fact]
    public void InvalidateChunk_WhileTheSavedMapIsStillBeingRead_RebakesItWhenItArrives()
    {
        ExploredMap earlier = this.Bound(_directory);
        this.Record(earlier, Vector2.Zero);
        earlier.TrySave(force: true);
        byte[] before = Pixels(earlier);
        for (int y = 4; y < 12; y++)
        {
            for (int x = 4; x < 12; x++)
            {
                _world.Buildings.ForcePlaceStructure(x, y, Carbon.Maps.Building.Structures.StructureKind.WoodWall);
            }
        }

        ExploredMap archive = new(_directory);
        lock (archive.FileWriteGate)
        {
            archive.BindWorld(Seed, "Aria");
            archive.Chunks.Invalidate(0, 0);
        }

        archive.TakeLoadedMap(wait: true);
        archive.RecordAroundPlayer(_world, null, Vector2.Zero, 0f, exploreRadiusChunks: 1);

        Pixels(archive).Should().NotEqual(before);
    }

    [Fact]
    public void Revision_StepsOnEveryChangeThatIsRedrawn()
    {
        ExploredMap archive = this.Bound(string.Empty);
        int start = archive.Revision;

        MapPinEntry pin = archive.Pins.Add(1f, 2f, MapPinIconKind.Home, "Camp")!;
        _ = archive.Pins.Rename(pin.Id, "Camp");
        _ = archive.Pins.SetIcon(pin.Id, MapPinIconKind.Home);
        archive.Revision.Should().Be(start + 1, "nothing changed after the pin was added");

        archive.Way.Stop();
        archive.Way.Stop();
        archive.Revision.Should().Be(start + 2);

        archive.Way.TrackLoot(new DeathLootTrail("elsewhere", 0f, 0f, new LootCountdown(new ManualClock(), 0L, 60)));
        archive.Way.Stop();
        archive.Revision.Should().Be(start + 4);
    }

    [Fact]
    public void StandingStill_BindingTheSameWorldAndRecording_AllocatesNothing()
    {
        ExploredMap archive = this.Bound(string.Empty);
        this.Record(archive, Vector2.Zero);

        AllocationResult result = AllocationProbe.Measure(100, 100, _ =>
        {
            archive.BindWorld(Seed, "Aria");
            archive.RecordAroundPlayer(_world, null, Vector2.Zero, 0f, exploreRadiusChunks: 1);
        });

        result.Bytes.Should().Be(0, result.ToString());
    }

    private static byte[] Pixels(ExploredMap archive)
    {
        archive.Chunks.TryGetSnapshot(0, 0, out ExploredChunkSnapshot? snapshot).Should().BeTrue();
        return [.. snapshot!.RgbaPixels];
    }

    private ExploredMap Bound(string directory)
    {
        ExploredMap archive = new(directory);
        archive.BindWorld(Seed, "Aria");
        archive.TakeLoadedMap(wait: true);
        return archive;
    }

    private void Record(ExploredMap archive, Vector2 at)
    {
        _world.UpdateAroundPosition(at, chunkRadius: 2, evictionRadius: 4);
        archive.RecordAroundPlayer(_world, null, at, 0f, exploreRadiusChunks: 1);
    }

    private void SavePin(string? worldId, string? character, string place)
    {
        ExploredMap archive = new(_directory) { Place = place };
        archive.BindWorld(Seed, character, worldId);
        archive.TakeLoadedMap(wait: true);
        _ = archive.Pins.Add(1f, 2f, MapPinIconKind.Home, "Base");
        archive.TrySave(force: true);
    }
}
