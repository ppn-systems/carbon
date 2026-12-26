// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Host.Lifecycle;
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence;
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

    // Another program's table of the same name, holding something that is not a whole number.
    private const string TextVersionSql =
        "CREATE TABLE schema_version (version TEXT NOT NULL); INSERT INTO schema_version VALUES ('1.1');";

    // Rounded, this would be the version of this build.
    private const string FractionVersionSql =
        "CREATE TABLE schema_version (version REAL NOT NULL); INSERT INTO schema_version VALUES (9.6);";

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
        (await database.ScalarAsync("SELECT COUNT(*) FROM schema_version WHERE version = " + DatabaseSchema.Version + ";").ConfigureAwait(true)).Should().Be(1);
        (await database.ScalarAsync("SELECT COUNT(*) FROM schema_version;").ConfigureAwait(true)).Should().Be(1);
    }

    /// <summary>
    /// Both databases grow from one schema (ADR-167), so their records differ only in the words for an id, a large number,
    /// bytes and a yes or no.
    /// </summary>
    [Fact]
    public async Task RecordedSchemas_DifferOnlyInTheFourWordsOfADialect()
    {
        SchemaDifferences.Between(
                await File.ReadAllLinesAsync(Recorded("sqlite.txt")).ConfigureAwait(true),
                await File.ReadAllLinesAsync(Recorded("postgres.txt")).ConfigureAwait(true))
            .Should().BeEmpty();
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
    [OnEachProvider(TextVersionSql, "no Carbon schema version")]
    [OnEachProvider(FractionVersionSql, "no Carbon schema version")]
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
            host.ExitCode.Should().Be((int)HostExitCode.SchemaMismatch, "its log:\n{0}", output);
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
