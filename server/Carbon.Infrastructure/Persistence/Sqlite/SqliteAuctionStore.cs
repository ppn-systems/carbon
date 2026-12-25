// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Infrastructure.Persistence.Sql;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite store of the auction house (ADR-086).</summary>
public sealed class SqliteAuctionStore : SqlAuctionStore
{
    /// <summary>Initializes a new instance of the <see cref="SqliteAuctionStore"/> class.</summary>
    /// <param name="factory">Where connections come from.</param>
    public SqliteAuctionStore(SqliteConnectionFactory factory)
        : base(new SqliteDatabase(factory))
    {
    }
}
