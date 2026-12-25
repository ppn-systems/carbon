// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Infrastructure.Persistence.Sql;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite store of friend lists and guilds (ADR-060). Ids are stored as text.</summary>
public sealed class SqliteSocialStore : SqlSocialStore
{
    /// <summary>Initializes a new instance of the <see cref="SqliteSocialStore"/> class.</summary>
    /// <param name="factory">Where connections come from.</param>
    public SqliteSocialStore(SqliteConnectionFactory factory)
        : base(new SqliteDatabase(factory))
    {
    }
}
