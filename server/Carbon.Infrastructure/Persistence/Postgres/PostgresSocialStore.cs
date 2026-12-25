// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Infrastructure.Persistence.Sql;
using Npgsql;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>PostgreSQL store of friend lists and guilds (ADR-060). Ids are stored as <c>UUID</c>.</summary>
public sealed class PostgresSocialStore : SqlSocialStore
{
    /// <summary>Initializes a new instance of the <see cref="PostgresSocialStore"/> class.</summary>
    /// <param name="dataSource">Where connections come from.</param>
    public PostgresSocialStore(NpgsqlDataSource dataSource)
        : base(new PostgresDatabase(dataSource))
    {
    }
}
