// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Infrastructure.Persistence.Postgres;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Npgsql;

namespace Carbon.Infrastructure.Persistence.Schema;

/// <summary>
/// The schema of this build in the configured database (ADR-119, ADR-167). An empty database gets it and is marked with
/// <see cref="Version"/>; a database of another version is refused and left as it is.
/// </summary>
public sealed class DatabaseSchema
{
    /// <summary>The version a database of this build carries.</summary>
    public const int Version = 10;

    private const string MarkSql = "INSERT INTO schema_version (version) VALUES (@version);";

    private const string MarkedSql = "SELECT version FROM schema_version;";

    private readonly SqlDatabase _database;
    private readonly SchemaDialect _dialect;

    /// <summary>Initializes a new instance of the <see cref="DatabaseSchema"/> class for a SQLite file.</summary>
    /// <param name="files">Where connections to the file come from.</param>
    public DatabaseSchema(SqliteConnectionFactory files)
        : this(new SqliteDatabase(files), new SqliteSchemaDialect(files))
    {
    }

    /// <summary>Initializes a new instance of the <see cref="DatabaseSchema"/> class for a PostgreSQL database.</summary>
    /// <param name="source">Where connections to the database come from.</param>
    public DatabaseSchema(NpgsqlDataSource source)
        : this(new PostgresDatabase(source), new PostgresSchemaDialect())
    {
    }

    private DatabaseSchema(SqlDatabase database, SchemaDialect dialect)
    {
        _database = database;
        _dialect = dialect;
    }

    /// <summary>Creates the schema in an empty database; a database that has it already is left alone.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="SchemaVersionException">The database has the schema of another version; nothing was changed.</exception>
    public async Task EnsureAsync(CancellationToken ct = default)
    {
        DbConnection? untouched = await _dialect.OpenReadOnlyAsync(ct).ConfigureAwait(false);
        if (untouched is not null)
        {
            await using ConfiguredAsyncDisposable untouchedScope = untouched.ConfigureAwait(false);
            _ = await this.IsCurrentAsync(untouched, transaction: null, ct).ConfigureAwait(false);
        }

        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);

        // Two servers starting together: the second waits here and then finds the schema of the first.
        await _dialect.LockAsync(conn, tx, ct).ConfigureAwait(false);
        if (await this.IsCurrentAsync(conn, tx, ct).ConfigureAwait(false))
        {
            return;
        }

        await SqlStatements.ExecuteAsync(conn, tx, SchemaText.For(_dialect), ct).ConfigureAwait(false);
        await SqlStatements.ExecuteAsync(conn, tx, MarkSql, ct, ("@version", Version)).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    private static async Task<long?> NumberAsync(DbConnection conn, DbTransaction? transaction, string sql, CancellationToken ct)
    {
        DbCommand command = SqlStatements.Command(conn, transaction, sql);
        await using ConfiguredAsyncDisposable scope = command.ConfigureAwait(false);
        object? value = await command.ExecuteScalarAsync(ct).ConfigureAwait(false);
        return value is null or DBNull ? null : Convert.ToInt64(value, CultureInfo.InvariantCulture);
    }

    /// <summary>Whether the database has this build's schema; <see langword="false"/> when it is empty.</summary>
    /// <exception cref="SchemaVersionException">It holds the schema of another version.</exception>
    private async Task<bool> IsCurrentAsync(DbConnection conn, DbTransaction? transaction, CancellationToken ct)
    {
        long? found = await NumberAsync(conn, transaction, _dialect.LookSql, ct).ConfigureAwait(false);
        if (found == 1)
        {
            found = await NumberAsync(conn, transaction, MarkedSql, ct).ConfigureAwait(false) ?? -1;
        }
        else if (found is null)
        {
            return false;
        }

        return found == Version
            ? true
            : throw new SchemaVersionException(_dialect.Name(conn), found < 0 ? null : found, Version, _dialect.Remedy);
    }
}
