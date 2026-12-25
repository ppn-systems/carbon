// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Infrastructure.Persistence.Sql;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite store of farm plots (ADR-103).</summary>
public sealed class SqliteFarmPlotStore : SqlFarmPlotStore
{
    /// <summary>Initializes a new instance of the <see cref="SqliteFarmPlotStore"/> class.</summary>
    /// <param name="factory">Where connections come from.</param>
    public SqliteFarmPlotStore(SqliteConnectionFactory factory)
        : base(new SqliteDatabase(factory))
    {
    }
}
