// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Infrastructure.Persistence.Sql;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite store of guild war results (ADR-097).</summary>
public sealed class SqliteGuildWarStore : SqlGuildWarStore
{
    /// <summary>Initializes a new instance of the <see cref="SqliteGuildWarStore"/> class.</summary>
    /// <param name="factory">Where connections come from.</param>
    public SqliteGuildWarStore(SqliteConnectionFactory factory)
        : base(new SqliteDatabase(factory))
    {
    }
}
