// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Infrastructure.Persistence;
using Carbon.Infrastructure.Persistence.Postgres;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The schema a server creates at start, and what it does with a database of another version (ADR-119).</summary>
public sealed class SchemaTests
{
    // What an older build leaves: tables of its own and a list of migrations, no version.
    private const string OlderBuildSql =
        "CREATE TABLE schema_migrations (id TEXT PRIMARY KEY); INSERT INTO schema_migrations VALUES ('0001_initial');";

    private const string OtherProgramSql = "CREATE TABLE invoices (id INTEGER PRIMARY KEY);";

    private const string NewerBuildSql =
        "CREATE TABLE schema_version (version INTEGER NOT NULL); INSERT INTO schema_version VALUES (99);";

    /// <summary>
    /// The files under <c>Schema/</c> were first read from a database that the 45 migrations had built, less the
    /// two columns of <c>characters</c> that nothing needs. A change to the schema changes them, and raises the version.
    /// </summary>
    [Theory]
    [OnEachProvider]
    public async Task Ensure_EmptyDatabase_BuildsTheRecordedSchemaOnce(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = database.Open();

        await stores.Schema.EnsureAsync().ConfigureAwait(true);
        await stores.Schema.EnsureAsync().ConfigureAwait(true);

        string expected = Recorded(provider == DatabaseProvider.Sqlite ? "sqlite.txt" : "postgres.txt");
        (await SchemaDescription.ReadAsync(database).ConfigureAwait(true))
            .Should().Equal(await File.ReadAllLinesAsync(expected).ConfigureAwait(true));
        (await database.ScalarAsync("SELECT COUNT(*) FROM schema_version WHERE version = " + (provider == DatabaseProvider.Sqlite ? SqliteSchema.Version : PostgresSchema.Version) + ";").ConfigureAwait(true)).Should().Be(1);
        (await database.ScalarAsync("SELECT COUNT(*) FROM schema_version;").ConfigureAwait(true)).Should().Be(1);
    }

    /// <summary>What the two schema texts have grown apart in, beyond the words the databases need (ADR-167).</summary>
    [Fact]
    public async Task RecordedSchemas_DifferInTheGrownColumns()
    {
        SchemaDifferences.Between(
                await File.ReadAllLinesAsync(Recorded("sqlite.txt")).ConfigureAwait(true),
                await File.ReadAllLinesAsync(Recorded("postgres.txt")).ConfigureAwait(true))
            .Should().Equal(
                "accounts.created_at_utc: kind INTEGER / timestamptz",
                "accounts.normalized_username: kind TEXT / varchar",
                "accounts.role_id: kind TEXT / varchar",
                "accounts.username: kind TEXT / varchar",
                "build_permissions.updated_at_utc: kind INTEGER / timestamptz",
                "character_bounties.slot_index: kind INTEGER / int2",
                "character_bounties.state: kind INTEGER / int2",
                "character_bounties.updated_at_utc: kind INTEGER / timestamptz",
                "character_codex.updated_at_utc: kind INTEGER / timestamptz",
                "characters.class_id: kind INTEGER / int2",
                "characters.name: kind TEXT / varchar",
                "characters.selected_hotbar_slot: kind INTEGER / int2",
                "characters.updated_at_utc: kind INTEGER / timestamptz",
                "gameplay_secret.created_at_utc: kind INTEGER / timestamptz",
                "gameplay_secret.id: kind INTEGER / int2",
                "guild_applications.character_name: kind TEXT / varchar",
                "remember_tokens.created_at_utc: kind INTEGER / timestamptz",
                "remember_tokens.expires_at_utc: kind INTEGER / timestamptz",
                "trader_stock.updated_at_utc: kind INTEGER / timestamptz",
                "world_chunk_deltas.updated_at_utc: kind INTEGER / timestamptz",
                "world_settings.created_at_utc: kind INTEGER / timestamptz",
                "world_settings.frequency: kind REAL / float8",
                "world_settings.id: kind INTEGER / int2",
                "world_settings.tile_size: kind REAL / float8");
    }

    [Theory]
    [OnEachProvider]
    public async Task Ensure_TwoServersStartingAtOnce_BothSucceed(DatabaseProvider provider)
    {
        // Several databases, so that the two really do overlap at least once.
        for (int attempt = 0; attempt < 5; attempt++)
        {
            using TestDatabase database = TestDatabase.Create(provider);
            using PersistenceStores one = database.Open();
            using PersistenceStores two = database.Open();
            TaskCompletionSource start = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Task[] servers = [ServerAsync(one, start.Task), ServerAsync(two, start.Task)];

            start.SetResult();
            await Task.WhenAll(servers).ConfigureAwait(true);

            (await database.ScalarAsync("SELECT COUNT(*) FROM schema_version;").ConfigureAwait(true)).Should().Be(1);
        }
    }

    [Theory]
    [OnEachProvider(OlderBuildSql, "no Carbon schema version")]
    [OnEachProvider(OtherProgramSql, "no Carbon schema version")]
    [OnEachProvider(NewerBuildSql, "schema version 99")]
    public async Task Ensure_DatabaseOfAnotherVersion_IsRefusedAndKept(DatabaseProvider provider, string made, string found)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        await database.ExecuteAsync(made).ConfigureAwait(true);
        System.Collections.Generic.IReadOnlyList<string> before = await SchemaDescription.ReadAsync(database).ConfigureAwait(true);
        using PersistenceStores stores = database.Open();

        Func<Task> start = () => stores.Schema.EnsureAsync();

        (await start.Should().ThrowAsync<SchemaVersionException>().ConfigureAwait(true))
            .Which.Message.Should().Contain(found).And.Contain(
                provider == DatabaseProvider.Sqlite ? database.File : database.File + " on ").And.Contain("To start anew");
        (await SchemaDescription.ReadAsync(database).ConfigureAwait(true)).Should().Equal(before);
    }

    [Fact]
    public async Task Host_OnADatabaseOfAnotherVersion_ExitsWithItsOwnCodeAndLeavesTheFileAsItWas()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("carbon-schema-");
        try
        {
            string database = Path.Combine(directory.FullName, "world.db");
            using (SqliteConnection connection = new($"Data Source={database};Pooling=False"))
            {
                await connection.OpenAsync().ConfigureAwait(true);
                using SqliteCommand command = connection.CreateCommand();
                command.CommandText = OlderBuildSql;
                _ = await command.ExecuteNonQueryAsync().ConfigureAwait(true);
            }

            byte[] before = await File.ReadAllBytesAsync(database).ConfigureAwait(true);
            using Process host = new();
            ConcurrentQueue<string> log = new();
            Configure(host.StartInfo, directory.FullName, database);
            host.OutputDataReceived += (_, e) => Record(e.Data);
            host.ErrorDataReceived += (_, e) => Record(e.Data);
            _ = host.Start();
            host.BeginOutputReadLine();
            host.BeginErrorReadLine();
            try
            {
                await host.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(60)).ConfigureAwait(true);
            }
            finally
            {
                if (!host.HasExited)
                {
                    host.Kill(entireProcessTree: true);
                }
            }

            string output = string.Join('\n', log);
            host.ExitCode.Should().Be(SchemaVersionException.ExitCode, "its log:\n{0}", output);
            output.Should().Contain(database).And.Contain("no Carbon schema version");
            (await File.ReadAllBytesAsync(database).ConfigureAwait(true)).Should().Equal(before);

            void Record(string? line)
            {
                if (line is not null)
                {
                    log.Enqueue(line);
                }
            }
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static string Recorded(string file) => Path.Combine(AppContext.BaseDirectory, "Schema", file);

    private static void Configure(ProcessStartInfo start, string directory, string database)
    {
        start.FileName = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Carbon.Host.dll"));
        start.ArgumentList.Add("--singleplayer");
        start.WorkingDirectory = directory;
        start.UseShellExecute = false;
        start.RedirectStandardInput = true;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        start.Environment["HOME"] = directory;
        start.Environment["XDG_CONFIG_HOME"] = directory;
        start.Environment["XDG_DATA_HOME"] = directory;
        start.Environment["CARBON_SINGLEPLAYER_SECRET"] = "schema-test-secret";
        start.Environment["CARBON_DB_PROVIDER"] = "sqlite";
        start.Environment["CARBON_DB_CONNECTION"] = "Data Source=" + database;
        start.Environment["CARBON_CONFIG_DIR"] = RepositoryPaths.ConfigDirectory;
        start.Environment["CARBON_TCP_PORT"] = FreePort().ToString(CultureInfo.InvariantCulture);
        start.Environment["CARBON_UDP_PORT"] = FreePort().ToString(CultureInfo.InvariantCulture);
        start.Environment["CARBON_WS_PORT"] = "0";
    }

    // The host refuses the database before it opens a listener; the ports only keep its configuration valid.
    private static int FreePort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static Task ServerAsync(PersistenceStores server, Task start) => Task.Run(async () =>
    {
        await start.ConfigureAwait(false);
        await server.Schema.EnsureAsync().ConfigureAwait(false);
    });
}
