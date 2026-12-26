// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Infrastructure.Persistence.Schema;
using Microsoft.Data.Sqlite;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>
/// The schema's start on a SQLite file. The factory's connections switch the file to WAL, which writes to it, so the first
/// look goes through a read-only one and a refused file stays byte for byte what it was. The transaction takes the write
/// lock at once, so it needs no lock of its own.
/// </summary>
internal sealed class SqliteSchemaDialect(SqliteConnectionFactory factory) : SchemaDialect
{
    private const string Look = """
        SELECT CASE
                 WHEN EXISTS (SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'schema_version') THEN 1
                 WHEN EXISTS (SELECT 1 FROM sqlite_master WHERE type = 'table') THEN -1
               END;
        """;

    private readonly SqliteConnectionFactory _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    public override string LookSql => Look;

    public override string Id => "TEXT";

    public override string Large => "INTEGER";

    public override string Bytes => "BLOB";

    public override string Flag => "INTEGER";

    public override string EmptyBytes => "X''";

    public override string Remedy => "give the server the path of a new database file";

    public override string Name(DbConnection conn) =>
        $"The database file {Path.GetFullPath(new SqliteConnectionStringBuilder(_factory.ConnectionString).DataSource)}";

    public override async Task<DbConnection?> OpenReadOnlyAsync(CancellationToken ct)
    {
        SqliteConnectionStringBuilder reader = new(_factory.ConnectionString) { Mode = SqliteOpenMode.ReadOnly, Pooling = false };
        if (!File.Exists(reader.DataSource))
        {
            return null;
        }

        SqliteConnection probe = new(reader.ConnectionString);
        try
        {
            await probe.OpenAsync(ct).ConfigureAwait(false);
            return probe;
        }
        catch
        {
            await probe.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }
}
