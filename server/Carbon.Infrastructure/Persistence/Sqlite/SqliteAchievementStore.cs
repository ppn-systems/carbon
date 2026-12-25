// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Infrastructure.Persistence.Sql;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite store of achievement progress (ADR-108).</summary>
public sealed class SqliteAchievementStore : SqlAchievementStore
{
    /// <summary>Initializes a new instance of the <see cref="SqliteAchievementStore"/> class.</summary>
    /// <param name="factory">Where connections come from.</param>
    public SqliteAchievementStore(SqliteConnectionFactory factory)
        : base(new SqliteDatabase(factory))
    {
    }
}
