// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Infrastructure.Persistence.Sql;
using Npgsql;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>PostgreSQL store of achievement progress (ADR-108).</summary>
public sealed class PostgresAchievementStore : SqlAchievementStore
{
    /// <summary>Initializes a new instance of the <see cref="PostgresAchievementStore"/> class.</summary>
    /// <param name="dataSource">Where connections come from.</param>
    public PostgresAchievementStore(NpgsqlDataSource dataSource)
        : base(new PostgresDatabase(dataSource))
    {
    }
}
