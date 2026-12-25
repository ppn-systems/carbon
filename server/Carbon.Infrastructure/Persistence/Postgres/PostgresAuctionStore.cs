// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Infrastructure.Persistence.Sql;
using Npgsql;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>PostgreSQL store of the auction house (ADR-086).</summary>
public sealed class PostgresAuctionStore : SqlAuctionStore
{
    /// <summary>Initializes a new instance of the <see cref="PostgresAuctionStore"/> class.</summary>
    /// <param name="dataSource">Where connections come from.</param>
    public PostgresAuctionStore(NpgsqlDataSource dataSource)
        : base(new PostgresDatabase(dataSource))
    {
    }
}
