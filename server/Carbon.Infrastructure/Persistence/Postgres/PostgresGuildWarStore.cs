// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Infrastructure.Persistence.Sql;
using Npgsql;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>PostgreSQL store of guild war results (ADR-097).</summary>
public sealed class PostgresGuildWarStore : SqlGuildWarStore
{
    /// <summary>Initializes a new instance of the <see cref="PostgresGuildWarStore"/> class.</summary>
    /// <param name="dataSource">Where connections come from.</param>
    public PostgresGuildWarStore(NpgsqlDataSource dataSource)
        : base(new PostgresDatabase(dataSource))
    {
    }
}
