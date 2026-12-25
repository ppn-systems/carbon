// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Infrastructure.Persistence.Sql;
using Npgsql;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>PostgreSQL store of farm plots (ADR-103).</summary>
public sealed class PostgresFarmPlotStore : SqlFarmPlotStore
{
    /// <summary>Initializes a new instance of the <see cref="PostgresFarmPlotStore"/> class.</summary>
    /// <param name="dataSource">Where connections come from.</param>
    public PostgresFarmPlotStore(NpgsqlDataSource dataSource)
        : base(new PostgresDatabase(dataSource))
    {
    }
}
