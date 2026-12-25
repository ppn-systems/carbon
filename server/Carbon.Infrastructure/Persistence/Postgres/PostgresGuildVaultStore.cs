// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Infrastructure.Persistence.Sql;
using Npgsql;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>PostgreSQL store of guild vaults (ADR-085).</summary>
public sealed class PostgresGuildVaultStore : SqlGuildVaultStore
{
    /// <summary>Initializes a new instance of the <see cref="PostgresGuildVaultStore"/> class.</summary>
    /// <param name="dataSource">Where connections come from.</param>
    public PostgresGuildVaultStore(NpgsqlDataSource dataSource)
        : base(new PostgresDatabase(dataSource))
    {
    }
}
