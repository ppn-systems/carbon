// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.World;
using Carbon.Runtime.Composition.Parts;
using Carbon.Runtime.Composition.Steps;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Database.Options;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// A local world opens its database with small pages and a dedicated server as the engine comes (<see cref="DatabaseMemory"/>);
/// neither changes which rows are kept.
/// </summary>
public sealed class DatabaseMemoryTests : IDisposable
{
    // More rows than several of the small pages hold, and fewer than one page of the engine's own.
    private const int Rows = 200;

    private readonly string _root = Directory.CreateTempSubdirectory("carbon-memory-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task OpenAsync_LocalWorld_TakesTheSmallestPages() =>
        (await this.PageSlotsOfALaunchAsync("--singleplayer").ConfigureAwait(true)).Should().Be(64);

    [Fact]
    public async Task OpenAsync_DedicatedServer_KeepsTheEnginesPages() =>
        (await this.PageSlotsOfALaunchAsync().ConfigureAwait(true)).Should().Be(new DatabaseOptions().PageSlotCapacity);

    [Theory]
    [InlineData(DatabaseMemory.LocalWorld, DatabaseMemory.LocalWorld)]
    [InlineData(DatabaseMemory.DedicatedServer, DatabaseMemory.LocalWorld)]
    [InlineData(DatabaseMemory.LocalWorld, DatabaseMemory.DedicatedServer)]
    public async Task OpenDirectory_AfterACleanClose_ReadsEveryRowWithEitherMemory(DatabaseMemory written, DatabaseMemory read)
    {
        string directory = Path.Combine(_root, "db");
        using (CarbonDatabase database = CarbonDatabase.OpenDirectory(directory, memory: written))
        {
            await WriteAsync(database).ConfigureAwait(true);
        }

        using CarbonDatabase reopened = CarbonDatabase.OpenDirectory(directory, memory: read);

        await ShouldHoldEveryRowAsync(reopened).ConfigureAwait(true);
        Directory.GetFiles(directory, "tier_swap*").Should().BeEmpty("no table leaves memory");
    }

    [Fact]
    public async Task OpenDirectory_LocalWorldStoppedWithoutDispose_ReadsEveryRow()
    {
        string directory = Path.Combine(_root, "db");
        using CarbonDatabase database = CarbonDatabase.OpenDirectory(directory, memory: DatabaseMemory.LocalWorld);
        await WriteAsync(database).ConfigureAwait(true);

        // What is on the disk now is what a process that is killed leaves.
        string left = Directory.CreateDirectory(Path.Combine(_root, "left")).FullName;
        foreach (string file in Directory.GetFiles(directory).Where(file => Path.GetFileName(file) != "db.lock"))
        {
            File.Copy(file, Path.Combine(left, Path.GetFileName(file)));
        }

        using CarbonDatabase reopened = CarbonDatabase.OpenDirectory(left, memory: DatabaseMemory.LocalWorld);

        await ShouldHoldEveryRowAsync(reopened).ConfigureAwait(true);
    }

    [Fact]
    public async Task CreateBackup_OfALocalWorld_RestoresEveryRowIntoAnEmptyDirectory()
    {
        string backup;
        using (CarbonDatabase database = CarbonDatabase.OpenDirectory(Path.Combine(_root, "db"), memory: DatabaseMemory.LocalWorld))
        {
            await WriteAsync(database).ConfigureAwait(true);
            backup = await database.CreateBackup(Path.Combine(_root, "backups"), keep: 1, new ManualClock(DateTimeOffset.UnixEpoch))
                .WriteAsync()
                .ConfigureAwait(true);
        }

        string restored = Directory.CreateDirectory(Path.Combine(_root, "restored")).FullName;
        File.Copy(backup, Path.Combine(restored, $"snap_{Path.GetFileNameWithoutExtension(backup).Split('-')[^1]}.dat"));

        using CarbonDatabase reopened = CarbonDatabase.OpenDirectory(restored, memory: DatabaseMemory.LocalWorld);

        await ShouldHoldEveryRowAsync(reopened).ConfigureAwait(true);
    }

    private static byte[] Payload(int row) => [(byte)row, (byte)(row >> 8), 7];

    private static Task WriteAsync(CarbonDatabase database)
    {
        List<ChunkDeltaRecord> rows = new(Rows);
        for (int i = 0; i < Rows; i++)
        {
            rows.Add(new ChunkDeltaRecord(i, -i, 1U, 1, Payload(i), "overworld"));
        }

        return database.ChunkDeltas.SaveBatchAsync(rows);
    }

    private static async Task ShouldHoldEveryRowAsync(CarbonDatabase database)
    {
        IReadOnlyList<ChunkDeltaRecord> rows = await database.ChunkDeltas.LoadAllAsync().ConfigureAwait(true);

        rows.Select(static row => row.ChunkX).Should().BeEquivalentTo(Enumerable.Range(0, Rows));
        rows.Should().OnlyContain(row => row.ChunkY == -row.ChunkX && row.Payload.SequenceEqual(Payload(row.ChunkX)));
    }

    private async Task<int> PageSlotsOfALaunchAsync(params string[] args)
    {
        Dictionary<string, string> env = new()
        {
            ["CARBON_DB_DIR"] = Path.Combine(_root, "db"),
        };
        ServerLaunch launch = HostFolders.Resolve(LaunchReader.Read(new RuntimeOptions(), env.GetValueOrDefault, args)).Launch;
        using ServerStores stores = await StoreStep.OpenAsync(launch).ConfigureAwait(true);
        return stores.Database.PageSlotCapacity;
    }
}
