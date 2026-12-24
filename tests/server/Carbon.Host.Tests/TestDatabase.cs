// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Infrastructure.Persistence;
using Carbon.Infrastructure.Persistence.Postgres;
using Carbon.Infrastructure.Persistence.Sqlite;
using Microsoft.Data.Sqlite;
using Npgsql;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// One empty database of a test, on the provider the test was given: a SQLite file, or a database of its own on the
/// server that <c>CARBON_TEST_POSTGRES</c> names (a connection string whose user may create databases). Disposing
/// removes it. Every store test takes its provider from <see cref="Providers"/>.
/// </summary>
internal sealed class TestDatabase : IDisposable
{
    private readonly string _name;
    private SqliteConnectionFactory? _sqlite;
    private NpgsqlDataSource? _postgres;

    private TestDatabase(DatabaseProvider provider, string name, string connectionString)
    {
        this.Provider = provider;
        _name = name;
        this.ConnectionString = connectionString;
    }

    /// <summary>SQLite, and PostgreSQL when <c>CARBON_TEST_POSTGRES</c> is set.</summary>
    public static TheoryData<DatabaseProvider> Providers
    {
        get
        {
            TheoryData<DatabaseProvider> providers = new();
            foreach (DatabaseProvider provider in Enabled)
            {
                providers.Add(provider);
            }

            return providers;
        }
    }

    /// <summary>The providers this run covers.</summary>
    public static IReadOnlyList<DatabaseProvider> Enabled => PostgresServer is null
        ? [DatabaseProvider.Sqlite]
        : [DatabaseProvider.Sqlite, DatabaseProvider.Postgres];

    private static string? PostgresServer => Environment.GetEnvironmentVariable("CARBON_TEST_POSTGRES") is { Length: > 0 } value ? value : null;

    public DatabaseProvider Provider { get; }

    public string ConnectionString { get; }

    /// <summary>The database file (SQLite only).</summary>
    public string File => _name;

    /// <summary>A byte literal of the provider's SQL.</summary>
    public string Blob(byte[] value) => this.Provider == DatabaseProvider.Sqlite
        ? $"X'{Convert.ToHexString(value)}'"
        : $"'\\x{Convert.ToHexString(value)}'::bytea";

    public static TestDatabase Create(DatabaseProvider provider)
    {
        if (provider == DatabaseProvider.Sqlite)
        {
            string path = Path.Combine(Path.GetTempPath(), $"carbon-test-{Guid.NewGuid():N}.db");
            return new TestDatabase(provider, path, $"Data Source={path}");
        }

        string name = $"carbon_test_{Guid.NewGuid():N}";
        Admin($"CREATE DATABASE {name};");
        return new TestDatabase(provider, name, new NpgsqlConnectionStringBuilder(PostgresServer) { Database = name }.ConnectionString);
    }

    /// <summary>The stores of a server on this database; a second call reads past the caches of the first.</summary>
    public PersistenceStores Open() => PersistenceStoreFactory.Create(this.Provider, this.ConnectionString);

    /// <summary><see cref="Open"/>, after the schema migrations a server runs at start.</summary>
    public async Task<PersistenceStores> OpenMigratedAsync()
    {
        PersistenceStores stores = this.Open();
        await stores.Migrator.MigrateAsync().ConfigureAwait(true);
        return stores;
    }

    /// <summary>The account store without the server's memory cache, so every read comes from the database.</summary>
    public IAccountStore Accounts => this.Provider == DatabaseProvider.Sqlite
        ? new SqliteAccountStore(this.Sqlite)
        : new PostgresAccountStore(this.Postgres);

    /// <summary>The character store without the server's memory cache.</summary>
    public ICharacterStore Characters => this.Provider == DatabaseProvider.Sqlite
        ? new SqliteCharacterStore(this.Sqlite)
        : new PostgresCharacterStore(this.Postgres);

    /// <summary>The remember-me token store without the server's memory cache.</summary>
    public IRememberTokenStore RememberTokens => this.Provider == DatabaseProvider.Sqlite
        ? new SqliteRememberTokenStore(this.Sqlite)
        : new PostgresRememberTokenStore(this.Postgres);

    private SqliteConnectionFactory Sqlite => _sqlite ??= new SqliteConnectionFactory(this.ConnectionString);

    private NpgsqlDataSource Postgres => _postgres ??= PostgresDataSourceFactory.Create(this.ConnectionString);

    /// <summary>Makes the database refuse one kind of write to one table, until <see cref="RepairAsync"/>.</summary>
    public Task BreakAsync(string table, string operation) => this.ExecuteAsync(this.Provider == DatabaseProvider.Sqlite
        ? $"CREATE TRIGGER broken BEFORE {operation} ON {table} BEGIN SELECT RAISE(ABORT, 'broken'); END;"
        : "CREATE OR REPLACE FUNCTION broken() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'broken'; END $$; " +
          $"CREATE TRIGGER broken BEFORE {operation} ON {table} FOR EACH ROW EXECUTE FUNCTION broken();");

    public Task RepairAsync(string table) => this.ExecuteAsync(
        this.Provider == DatabaseProvider.Sqlite ? "DROP TRIGGER broken;" : $"DROP TRIGGER broken ON {table};");

    public async Task ExecuteAsync(string sql)
    {
        using DbConnection connection = await this.ConnectAsync().ConfigureAwait(true);
        using DbCommand command = connection.CreateCommand();
        command.CommandText = sql;
        _ = await command.ExecuteNonQueryAsync().ConfigureAwait(true);
    }

    public async Task<object?> ValueAsync(string sql)
    {
        using DbConnection connection = await this.ConnectAsync().ConfigureAwait(true);
        using DbCommand command = connection.CreateCommand();
        command.CommandText = sql;
        return await command.ExecuteScalarAsync().ConfigureAwait(true);
    }

    public async Task<long> ScalarAsync(string sql) =>
        Convert.ToInt64(await this.ValueAsync(sql).ConfigureAwait(true), CultureInfo.InvariantCulture);

    public void Dispose()
    {
        _sqlite?.Dispose();
        _postgres?.Dispose();
        if (this.Provider == DatabaseProvider.Sqlite)
        {
            SqliteConnection.ClearAllPools();
            foreach (string file in new[] { _name, _name + "-wal", _name + "-shm" })
            {
                System.IO.File.Delete(file);
            }

            return;
        }

        Admin($"DROP DATABASE IF EXISTS {_name} WITH (FORCE);");
    }

    private static void Admin(string sql)
    {
        using NpgsqlConnection connection = new(new NpgsqlConnectionStringBuilder(PostgresServer) { Pooling = false }.ConnectionString);
        connection.Open();
        using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = sql;
        _ = command.ExecuteNonQuery();
    }

    private async Task<DbConnection> ConnectAsync()
    {
        DbConnection connection = this.Provider == DatabaseProvider.Sqlite
            ? new SqliteConnection(this.ConnectionString)
            : new NpgsqlConnection(new NpgsqlConnectionStringBuilder(this.ConnectionString) { Pooling = false }.ConnectionString);
        await connection.OpenAsync().ConfigureAwait(true);
        return connection;
    }
}
