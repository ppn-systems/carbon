// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace Carbon.Host.Tests;

/// <summary>A start the real host does not go on with is one sentence and a code, without a stack trace.</summary>
public sealed class HostRefusedStartTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("carbon-refused-");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        _directory.Delete(recursive: true);
    }

    [LinuxAndMacFact]
    public async Task RefusedVariable_IsOneLineAndTwo()
    {
        string line = await this.RefusalAsync(new() { ["CARBON_WORLD_SEED"] = "abc" }).ConfigureAwait(true);

        line.Should().Be("CARBON_WORLD_SEED must be a whole number from 0 to 18446744073709551615, not 'abc'.");
    }

    [LinuxAndMacFact]
    public async Task UnknownArgument_IsOneLineAndTwo()
    {
        string line = await this.RefusalAsync([], "--nope").ConfigureAwait(true);

        line.Should().StartWith("Unknown argument '--nope'.");
    }

    [LinuxAndMacFact]
    public async Task BrokenDocument_IsOneLineThatNamesItAndTwo()
    {
        string config = this.CopyOfTheConfig();
        await File.WriteAllTextAsync(Path.Combine(config, "skills.json"), """{ "skills": 5 }""").ConfigureAwait(true);

        string line = await this.RefusalAsync(new() { ["CARBON_CONFIG_DIR"] = config }).ConfigureAwait(true);

        line.Should().Contain("skills.json");
    }

    [LinuxAndMacFact]
    public Task TextForANumberInTheChatRules_IsOneLineThatNamesTheFileAndTwo() =>
        this.RefusesTextForANumberAsync("chat.json", "\"maxTextLength\": 160", "\"maxTextLength\": \"160\"");

    [LinuxAndMacFact]
    public Task TextForANumberInTheStructures_IsOneLineThatNamesTheFileAndTwo() =>
        this.RefusesTextForANumberAsync("structures.json", "\"builderReachTiles\": 3", "\"builderReachTiles\": \"3\"");

    [LinuxAndMacFact]
    public async Task BrokenSpawning_IsNamedAsItselfAndNotAsTheMonsters()
    {
        string config = this.CopyOfTheConfig();
        await File.WriteAllTextAsync(Path.Combine(config, "spawning.json"), "[]").ConfigureAwait(true);

        string line = await this.RefusalAsync(new() { ["CARBON_CONFIG_DIR"] = config }).ConfigureAwait(true);

        line.Should().Contain("spawning.json").And.NotContain("monsters.json");
    }

    [LinuxAndMacFact]
    public async Task RefusedValueInSpawning_IsOneLineThatNamesTheFileOnceAndTwo()
    {
        string config = this.CopyOfTheConfig();
        string path = Path.Combine(config, "spawning.json");
        JsonNode spawning = JsonNode.Parse(await File.ReadAllTextAsync(path).ConfigureAwait(true))!;
        spawning["dayEliteChance"] = 2;
        await File.WriteAllTextAsync(path, spawning.ToJsonString()).ConfigureAwait(true);

        string line = await this.RefusalAsync(new() { ["CARBON_CONFIG_DIR"] = config }).ConfigureAwait(true);

        line.Should().Be("spawning.json: Elite chances must lie in [0, 1].");
    }

    [LinuxAndMacFact]
    public async Task NullSpawnTable_IsRefusedBeforeItIsReadAsOneLineAndTwo()
    {
        string config = this.CopyOfTheConfig();
        string path = Path.Combine(config, "spawning.json");
        JsonNode spawning = JsonNode.Parse(await File.ReadAllTextAsync(path).ConfigureAwait(true))!;
        spawning["spawnTables"] = new JsonArray([null]);
        await File.WriteAllTextAsync(path, spawning.ToJsonString()).ConfigureAwait(true);

        string line = await this.RefusalAsync(new() { ["CARBON_CONFIG_DIR"] = config }).ConfigureAwait(true);

        line.Should().Be("Config file 'spawning.json': A list holds null at $.spawnTables[0].");
    }

    [LinuxAndMacFact]
    public async Task MissingConfigFolder_IsOneLineAndTwo()
    {
        string missing = Path.Combine(_directory.FullName, "nowhere");

        string line = await this.RefusalAsync(new() { ["CARBON_CONFIG_DIR"] = missing }).ConfigureAwait(true);

        line.Should().Be($"Config directory '{missing}' does not exist.");
    }

    [LinuxAndMacFact]
    public async Task ConnectionStringNobodyCanRead_IsRefusedWithoutItsText()
    {
        string line = await this.RefusalAsync(new() { ["CARBON_DB_CONNECTION"] = "Data Source=x.db;Password=ab;hunter2" }).ConfigureAwait(true);

        line.Should().Be("CARBON_DB_CONNECTION is not a connection string the database understands.");
    }

    [LinuxAndMacFact]
    public async Task AnyOtherFailure_IsOneCriticalEntryAndOne()
    {
        // A database inside something that is a file cannot be opened; that is no setting the server could refuse.
        string file = Path.Combine(_directory.FullName, "file");
        await File.WriteAllTextAsync(file, "not a folder").ConfigureAwait(true);
        using HostProcess host = this.Start(new() { ["CARBON_DB_CONNECTION"] = "Data Source=" + Path.Combine(file, "carbon.db") });
        await host.WaitForExitAsync().ConfigureAwait(true);

        host.ExitCode.Should().Be(1, host.Log);
        HostLogRecord.Of(host).Should().ContainSingle(line => line.StartsWith("crit:", StringComparison.Ordinal))
            .Which.Should().Be("crit: The server could not start.");
    }

    private async Task RefusesTextForANumberAsync(string file, string number, string text)
    {
        string config = this.CopyOfTheConfig();
        string path = Path.Combine(config, file);
        string json = await File.ReadAllTextAsync(path).ConfigureAwait(true);
        json.Should().Contain(number);
        await File.WriteAllTextAsync(path, json.Replace(number, text, StringComparison.Ordinal)).ConfigureAwait(true);

        string line = await this.RefusalAsync(new() { ["CARBON_CONFIG_DIR"] = config }).ConfigureAwait(true);

        line.Should().Contain(file);
    }

    private async Task<string> RefusalAsync(Dictionary<string, string> environment, params string[] args)
    {
        using HostProcess host = this.Start(environment, args);
        await host.WaitForExitAsync().ConfigureAwait(true);

        host.ExitCode.Should().Be(2, host.Log);
        return host.Errors.Should().ContainSingle(host.Log).Subject;
    }

    private HostProcess Start(Dictionary<string, string> environment, params string[] args) =>
        new(_directory.FullName, Path.Combine(_directory.FullName, "carbon.db"), environment, args);

    private string CopyOfTheConfig()
    {
        string target = Directory.CreateDirectory(Path.Combine(_directory.FullName, "config")).FullName;
        foreach (string source in Directory.EnumerateFiles(RepositoryPaths.ConfigDirectory, "*", SearchOption.AllDirectories))
        {
            string copy = Path.Combine(target, Path.GetRelativePath(RepositoryPaths.ConfigDirectory, source));
            _ = Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(source, copy);
        }

        return target;
    }
}
