// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Carbon.Host.Lifecycle;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace Carbon.Host.Tests;

/// <summary>
/// The start of the real host as it is recorded: what it says on the way, in order, and the code and last words of each
/// ending a process can be brought to (a failed tick and a failed last save are proven at <see cref="HostLifetime"/>).
/// </summary>
public sealed class HostStartRecordTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("carbon-start-");

    private string Database => Path.Combine(_directory.FullName, "carbon.db");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        _directory.Delete(recursive: true);
    }

    [LinuxAndMacFact]
    public async Task PublicServer_SaysTheseLines_AndAStopEndsWithZero()
    {
        using HostProcess host = this.Start(new() { ["CARBON_WORLD_SEED"] = "4242" });
        await host.WaitForAsync("Carbon.Host ready").ConfigureAwait(true);
        await HostSignalShutdownTests.SendSigtermAsync(host.Id).ConfigureAwait(true);
        await host.WaitForExitAsync().ConfigureAwait(true);

        host.ExitCode.Should().Be(0, host.Log);
        host.Output.Should().NotContain(line => line.StartsWith("CARBON_HOST_READY", StringComparison.Ordinal));
        HostLogRecord.Of(host).Should().Equal(
            "info: Loaded server configuration from <path>.",
            "info: Loaded <n> config documents from <path> (manifest v1, mods=0).",
            "info: Carbon.Host ready (Provider=Sqlite, Seed=4242, TickRate=30Hz, TCP=<port>, UDP=<port>, WS=0/ws/, PublicKey=<key>).",
            "info: Received SIGTERM; saving the world and shutting down.",
            "info: Final persistence flush completed in <n> ms.");
    }

    [LinuxAndMacFact]
    public async Task LocalWorld_SaysTheseLines_AndTheClosedInputEndsItWithZero()
    {
        using HostProcess host = this.Start(LocalWorld());
        await host.WaitForAsync("Carbon.Host ready").ConfigureAwait(true);
        host.CloseInput();
        await host.WaitForExitAsync().ConfigureAwait(true);

        host.ExitCode.Should().Be(0, host.Log);
        host.Output.Should().ContainSingle(line => line.StartsWith("CARBON_HOST_READY tcp=", StringComparison.Ordinal));
        HostLogRecord.Of(host).Should().Equal(
            "info: Loaded server configuration from <path>.",
            "info: Loaded <n> config documents from <path> (manifest v1, mods=0).",
            "info: Carbon.Host ready (Provider=Sqlite, Seed=1337, TickRate=30Hz, TCP=<port>, UDP=<port>, WS=0/ws/, PublicKey=<key>).",
            "info: Final persistence flush completed in <n> ms.");
    }

    [LinuxAndMacFact]
    public async Task VerifyBoot_SaysTheseLines_AndEndsWithZero()
    {
        using HostProcess host = this.Start(new() { ["CARBON_WORLD_SEED"] = "4242" }, "--verify-boot");
        await host.WaitForExitAsync().ConfigureAwait(true);

        host.ExitCode.Should().Be(0, host.Log);
        HostLogRecord.Of(host).Should().Equal(
            "info: Loaded server configuration from <path>.",
            "info: Loaded <n> config documents from <path> (manifest v1, mods=0).",
            "info: Boot verification succeeded (Provider=Sqlite, Seed=4242, GeneratorVersion=2).");
    }

    [LinuxAndMacFact]
    public async Task LocalWorldWithoutASecret_EndsWithTwo()
    {
        using HostProcess host = this.Start(new() { ["CARBON_SINGLEPLAYER"] = "1" });
        await host.WaitForExitAsync().ConfigureAwait(true);

        host.ExitCode.Should().Be(2, host.Log);
        host.Errors[^1].Should().Be("Singleplayer mode requires CARBON_SINGLEPLAYER_SECRET (at least 16 characters).");
    }

    [LinuxAndMacFact]
    public async Task LocalWorldOpenElsewhere_EndsWithThree()
    {
        using FileStream otherGame = new(this.Database + WorldLock.FileSuffix, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        using HostProcess host = this.Start(LocalWorld());
        await host.WaitForExitAsync().ConfigureAwait(true);

        host.ExitCode.Should().Be(3, host.Log);
        host.Errors[^1].Should().Be("This world is already open in another game.");
    }

    [LinuxAndMacFact]
    public async Task DatabaseOfAnotherSchema_EndsWithFour()
    {
        using (SqliteConnection connection = new("Data Source=" + this.Database + ";Pooling=False"))
        {
            await connection.OpenAsync().ConfigureAwait(true);
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE another_program (id INTEGER);";
            _ = await command.ExecuteNonQueryAsync().ConfigureAwait(true);
        }

        using HostProcess host = this.Start([]);
        await host.WaitForExitAsync().ConfigureAwait(true);

        host.ExitCode.Should().Be(4, host.Log);
        host.Errors[^1].Should().Contain("has no Carbon schema version").And.Contain("Nothing in it was changed.");
    }

    [LinuxAndMacFact]
    public async Task DatabaseOfAnotherSeed_EndsWithFive()
    {
        using (HostProcess first = this.Start(new() { ["CARBON_WORLD_SEED"] = "1" }, "--verify-boot"))
        {
            await first.WaitForExitAsync().ConfigureAwait(true);
            first.ExitCode.Should().Be(0, first.Log);
        }

        using HostProcess host = this.Start(new() { ["CARBON_WORLD_SEED"] = "2" });
        await host.WaitForExitAsync().ConfigureAwait(true);

        host.ExitCode.Should().Be(5, host.Log);
        host.Errors[^1].Should().Contain("world seed 1, not 2 (CARBON_WORLD_SEED, or worldSeed in worlds.json)");
    }

    private static Dictionary<string, string> LocalWorld() => new(StringComparer.Ordinal)
    {
        ["CARBON_SINGLEPLAYER"] = "1",
        ["CARBON_SINGLEPLAYER_SECRET"] = new string('s', 32),
    };

    private HostProcess Start(Dictionary<string, string> environment, params string[] args) =>
        new(_directory.FullName, this.Database, environment, args);
}
