// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Infrastructure.Persistence.Sql;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite store of the mail (ADR-110).</summary>
public sealed class SqliteMailStore : SqlMailStore
{
    /// <summary>Initializes a new instance of the <see cref="SqliteMailStore"/> class.</summary>
    /// <param name="factory">Where connections come from.</param>
    public SqliteMailStore(SqliteConnectionFactory factory)
        : base(new SqliteDatabase(factory))
    {
    }
}
