// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Host.Lifecycle;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Host.Composition;
using Carbon.Infrastructure.Persistence;
using Carbon.Maps.Generators;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A database keeps what its stored worlds grow from, and a server with other values does not start on it (ADR-175 D1).</summary>
public sealed class WorldSettingsTests
{
    private static readonly WorldSettingsRecord s_overworld = new("overworld", 1001UL, 0.0008f, 32f, "procedural", ProceduralWorldGenerator.GeneratorVersion);
    private static readonly WorldSettingsRecord s_skyhaven = new("skyhaven", 50501UL, 0.02f, 32f, "skyhaven", ProceduralWorldGenerator.GeneratorVersion);

    [Theory]
    [OnEachProvider]
    public async Task Add_KeepsTheRowOfTheFirstBoot_AndAddsTheNewWorld(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        WorldSettingsRecord first = s_overworld with { Seed = ulong.MaxValue };

        await stores.WorldSettings.AddAsync([first]).ConfigureAwait(true);
        await stores.WorldSettings.AddAsync([s_overworld with { Seed = 7UL, TileSize = 16f }, s_skyhaven]).ConfigureAwait(true);

        (await stores.WorldSettings.LoadAllAsync().ConfigureAwait(true)).Should().BeEquivalentTo([first, s_skyhaven]);
    }

    [Theory]
    [InlineData(8UL, 0.0008f, 32f, "procedural", "*world 'overworld' with world seed 7, not 8 (CARBON_WORLD_SEED, or worldSeed in worlds.json)*")]
    [InlineData(7UL, 0.02f, 32f, "procedural", "*world 'overworld' with frequency 0.0008, not 0.02 (worlds.json)*")]
    [InlineData(7UL, 0.0008f, 16f, "procedural", "*world 'overworld' with tile size 32, not 16 (worlds.json)*")]
    [InlineData(7UL, 0.0008f, 32f, "cavern", "*world 'overworld' with generator 'procedural', not 'cavern' (worlds.json)*")]
    public void Compare_AnyValueDiffers_NamesTheWorldAndBothValues(ulong seed, float frequency, float tileSize, string generator, string message)
    {
        WorldSettingsRecord stored = s_overworld with { Seed = 7UL };

        WorldSettingsComparison compared = WorldSettingsComparison.Of(
            [stored], [new("overworld", seed, frequency, tileSize, generator, stored.GeneratorVersion), s_skyhaven], new HashSet<string>());

        compared.Differing.Should().ContainSingle().Which.Should().Match(message);
        compared.Unknown.Should().Equal(s_skyhaven);
    }

    [Theory]
    [OnEachProvider]
    public async Task Check_AWorldStoredByAnotherGeneratorVersion_IsRefused_AndNothingIsWritten(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        WorldSettingsRecord older = s_overworld with { GeneratorVersion = ProceduralWorldGenerator.GeneratorVersion - 1 };
        await stores.WorldSettings.AddAsync([older]).ConfigureAwait(true);

        Func<Task> start = () => WorldSettingsStep.CheckAsync(stores.WorldSettings, WorldTemplateCatalog.LoadEmbedded(), 1001UL);

        RefusedStartException refused = (await start.Should().ThrowAsync<RefusedStartException>().ConfigureAwait(true)).Which;
        refused.Code.Should().Be(HostExitCode.TerrainMismatch);
        refused.Message.Should().Contain("world 'overworld' with generator version 1, not 2 (this build of the server)");
        (await stores.WorldSettings.LoadAllAsync().ConfigureAwait(true)).Should().Equal(older);
    }

    [Theory]
    [OnEachProvider]
    public async Task Check_ANewWorldInAnOldDatabase_GetsItsRow_AndAWorldWithoutChunksNone(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        await stores.WorldSettings.AddAsync([s_overworld]).ConfigureAwait(true);

        await WorldSettingsStep.CheckAsync(stores.WorldSettings, WorldTemplateCatalog.LoadEmbedded(), 1001UL).ConfigureAwait(true);

        IReadOnlyList<WorldSettingsRecord> rows = await stores.WorldSettings.LoadAllAsync().ConfigureAwait(true);
        rows.Select(row => (row.WorldId, row.Seed)).Should().BeEquivalentTo(
            [("overworld", 1001UL), ("skyhaven", 50501UL), ("caverns", 1001UL)]);
    }

    [Theory]
    [OnEachProvider]
    public async Task Check_AWorldGoneFromTheDocument_IsNotCompared_AndItsRowStays(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        WorldSettingsRecord gone = new("moon", 1UL, 0.5f, 8f, "procedural", 1);
        await stores.WorldSettings.AddAsync([gone]).ConfigureAwait(true);

        await WorldSettingsStep.CheckAsync(stores.WorldSettings, WorldTemplateCatalog.LoadEmbedded(), 1001UL).ConfigureAwait(true);

        (await stores.WorldSettings.LoadAllAsync().ConfigureAwait(true)).Should().Contain(gone);
    }

    [Theory]
    [OnEachProvider]
    public async Task Check_OneWorldDiffersBesideOneThatIsNew_IsRefused_AndNothingIsWritten(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        WorldSettingsRecord skyhaven = s_skyhaven with { Seed = 1UL };
        await stores.WorldSettings.AddAsync([skyhaven]).ConfigureAwait(true);

        Func<Task> start = () => WorldSettingsStep.CheckAsync(stores.WorldSettings, WorldTemplateCatalog.LoadEmbedded(), 1001UL);

        RefusedStartException refused = (await start.Should().ThrowAsync<RefusedStartException>().ConfigureAwait(true)).Which;
        refused.Code.Should().Be(HostExitCode.TerrainMismatch);
        refused.Message.Should().Contain("world 'skyhaven' with world seed 1, not 50501 (worlds.json)");
        (await stores.WorldSettings.LoadAllAsync().ConfigureAwait(true)).Should().Equal(skyhaven);
    }

    [Theory]
    [OnEachProvider]
    public async Task Check_AStoredWorldTheDocumentNowBuildsAnew_IsStillCompared(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        await stores.WorldSettings.AddAsync([s_overworld]).ConfigureAwait(true);
        WorldTemplateCatalog worlds = WorldTemplateCatalog.LoadFromJson(
            """{ "journeys": { "waystoneSeconds": 5, "recallSeconds": 5, "balloonSeconds": 2, "breakDistance": 4 }, "worlds": [ { "worldId": "overworld", "worldKind": "Overworld", "generatorKind": "warfield", "tileSize": 32, "frequency": 0.0008 } ] }""");

        Func<Task> start = () => WorldSettingsStep.CheckAsync(stores.WorldSettings, worlds, 1001UL);

        RefusedStartException refused = (await start.Should().ThrowAsync<RefusedStartException>().ConfigureAwait(true)).Which;
        refused.Code.Should().Be(HostExitCode.TerrainMismatch);
        refused.Message.Should().Contain("generator 'procedural', not 'warfield'").And.NotContain("\n");
    }

    [Fact]
    public async Task Host_StartedWithAnotherSeed_ExitsWithItsOwnCodeAndChangesNothing()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("carbon-terrain-");
        try
        {
            string database = Path.Combine(directory.FullName, "world.db");
            (int first, string firstLog) = await VerifyBootAsync(directory.FullName, database, "1001").ConfigureAwait(true);
            first.Should().Be(0, "its log:\n{0}", firstLog);
            SqliteConnection.ClearAllPools();
            byte[] before = await File.ReadAllBytesAsync(database).ConfigureAwait(true);

            (int second, string secondLog) = await VerifyBootAsync(directory.FullName, database, "2002").ConfigureAwait(true);

            second.Should().Be((int)HostExitCode.TerrainMismatch, "its log:\n{0}", secondLog);
            secondLog.Should().Contain("world seed 1001, not 2002");
            (await File.ReadAllBytesAsync(database).ConfigureAwait(true)).Should().Equal(before);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Host_OverworldFrequencyChangedInWorldsJson_ExitsWithItsOwnCodeAndChangesNothing()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("carbon-terrain-");
        try
        {
            string database = Path.Combine(directory.FullName, "world.db");
            (int first, string firstLog) = await VerifyBootAsync(directory.FullName, database, "1001").ConfigureAwait(true);
            first.Should().Be(0, "its log:\n{0}", firstLog);
            SqliteConnection.ClearAllPools();
            byte[] before = await File.ReadAllBytesAsync(database).ConfigureAwait(true);
            string config = CopyOfTheConfig(directory.FullName, "\"frequency\": 0.0008", "\"frequency\": 0.0009");

            (int second, string secondLog) = await VerifyBootAsync(directory.FullName, database, "1001", config).ConfigureAwait(true);

            second.Should().Be((int)HostExitCode.TerrainMismatch, "its log:\n{0}", secondLog);
            secondLog.Should().Contain("overworld").And.Contain("frequency 0.0008, not 0.0009").And.Contain("worlds.json");
            (await File.ReadAllBytesAsync(database).ConfigureAwait(true)).Should().Equal(before);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            directory.Delete(recursive: true);
        }
    }

    // The first world of worlds.json that holds the text is the overworld: Skyhaven has its own frequency.
    private static string CopyOfTheConfig(string directory, string text, string replacement)
    {
        string target = Path.Combine(directory, "config");
        foreach (string source in Directory.EnumerateFiles(RepositoryPaths.ConfigDirectory, "*", SearchOption.AllDirectories))
        {
            string copy = Path.Combine(target, Path.GetRelativePath(RepositoryPaths.ConfigDirectory, source));
            _ = Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(source, copy);
        }

        string worlds = Path.Combine(target, "worlds.json");
        string json = File.ReadAllText(worlds);
        int at = json.IndexOf(text, StringComparison.Ordinal);
        at.Should().BeGreaterThanOrEqualTo(0);
        File.WriteAllText(worlds, json[..at] + replacement + json[(at + text.Length)..]);
        return target;
    }

    private static async Task<(int ExitCode, string Log)> VerifyBootAsync(string directory, string database, string seed, string? config = null)
    {
        using Process host = new();
        ConcurrentQueue<string> log = new();
        ProcessStartInfo start = host.StartInfo;
        start.FileName = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Carbon.Host.dll"));
        start.ArgumentList.Add("--verify-boot");
        start.WorkingDirectory = directory;
        start.UseShellExecute = false;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        start.Environment["HOME"] = directory;
        start.Environment["XDG_CONFIG_HOME"] = directory;
        start.Environment["XDG_DATA_HOME"] = directory;
        start.Environment["CARBON_DB_PROVIDER"] = "sqlite";
        start.Environment["CARBON_DB_CONNECTION"] = "Data Source=" + database;
        start.Environment["CARBON_CONFIG_DIR"] = config ?? RepositoryPaths.ConfigDirectory;
        start.Environment["CARBON_WORLD_SEED"] = seed;
        host.OutputDataReceived += (_, e) => Record(e.Data);
        host.ErrorDataReceived += (_, e) => Record(e.Data);
        _ = host.Start();
        host.BeginOutputReadLine();
        host.BeginErrorReadLine();
        try
        {
            await host.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(120)).ConfigureAwait(false);
        }
        finally
        {
            if (!host.HasExited)
            {
                host.Kill(entireProcessTree: true);
            }
        }

        return (host.ExitCode, string.Join('\n', log));

        void Record(string? line)
        {
            if (line is not null)
            {
                log.Enqueue(line);
            }
        }
    }
}
