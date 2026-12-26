// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Host.Lifecycle;
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Infrastructure.Persistence;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A database keeps the terrain settings of its world, and a server with others does not start on it (ADR-128).</summary>
public sealed class WorldSettingsTests
{
    [Theory]
    [OnEachProvider]
    public async Task GetOrCreate_KeepsTheSettingsOfTheFirstBoot(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        WorldSettingsRecord first = new(ulong.MaxValue, 0.0008f, 32f);

        WorldSettingsRecord created = await stores.WorldSettings.GetOrCreateAsync(first).ConfigureAwait(true);
        WorldSettingsRecord later = await stores.WorldSettings.GetOrCreateAsync(new(7UL, 0.01f, 16f)).ConfigureAwait(true);

        created.Should().Be(first);
        later.Should().Be(first, "a stored row is never changed");
    }

    [Theory]
    [InlineData(8UL, 0.0008f, 32f, "*world seed 7, not 8*")]
    [InlineData(7UL, 0.02f, 32f, "*frequency 0.0008, not 0.02*")]
    [InlineData(7UL, 0.0008f, 16f, "*tile size 32, not 16*")]
    public void ThrowIfDifferent_AnyValueDiffers_NamesBothValues(ulong seed, float frequency, float tileSize, string message)
    {
        WorldSettingsRecord stored = new(7UL, 0.0008f, 32f);

        Action start = () => WorldSettingsMismatchException.ThrowIfDifferent(stored, new(seed, frequency, tileSize));

        start.Should().Throw<WorldSettingsMismatchException>().WithMessage(message);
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

    private static async Task<(int ExitCode, string Log)> VerifyBootAsync(string directory, string database, string seed)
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
        start.Environment["CARBON_CONFIG_DIR"] = RepositoryPaths.ConfigDirectory;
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
