// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Data.Common;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Infrastructure.Persistence.Schema;
using Npgsql;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>
/// The schema's start on a PostgreSQL database: an advisory lock holds off a second server, and the tables an extension
/// brought do not make a database a used one.
/// </summary>
internal sealed class PostgresSchemaDialect : SchemaDialect
{
    private const long SchemaAdvisoryLockId = 0x434152424F4E4442L;

    private const string LockSql = "SELECT pg_advisory_xact_lock(@lock_id);";

    private const string Look = """
        SELECT CASE
                 WHEN to_regclass('schema_version') IS NOT NULL THEN 1
                 WHEN EXISTS (
                        SELECT 1 FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                        WHERE n.nspname = current_schema() AND c.relkind IN ('r', 'p', 'f')
                          AND NOT EXISTS (SELECT 1 FROM pg_depend d
                                          WHERE d.classid = 'pg_class'::regclass AND d.objid = c.oid AND d.deptype = 'e'))
                 THEN -1
               END;
        """;

    public override string LookSql => Look;

    public override string Id => "UUID";

    public override string Large => "BIGINT";

    public override string Bytes => "BYTEA";

    public override string Flag => "BOOLEAN";

    public override string EmptyBytes => "'\\x'::bytea";

    public override string Remedy => "point the server's connection string at an empty database";

    public override string Name(DbConnection conn)
    {
        NpgsqlConnection postgres = (NpgsqlConnection)conn;
        return string.Create(CultureInfo.InvariantCulture, $"The PostgreSQL database {postgres.Database} on {postgres.Host}:{postgres.Port}");
    }

    public override Task LockAsync(DbConnection conn, DbTransaction tx, CancellationToken ct) =>
        SqlStatements.ExecuteAsync(conn, tx, LockSql, ct, ("@lock_id", SchemaAdvisoryLockId));
}
