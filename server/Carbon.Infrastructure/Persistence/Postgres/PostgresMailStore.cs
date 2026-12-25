// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Infrastructure.Persistence.Sql;
using Npgsql;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>PostgreSQL store of the mail (ADR-110).</summary>
public sealed class PostgresMailStore : SqlMailStore
{
    /// <summary>Initializes a new instance of the <see cref="PostgresMailStore"/> class.</summary>
    /// <param name="dataSource">Where connections come from.</param>
    public PostgresMailStore(NpgsqlDataSource dataSource)
        : base(new PostgresDatabase(dataSource))
    {
    }
}
