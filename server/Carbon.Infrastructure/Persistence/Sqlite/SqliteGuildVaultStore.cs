// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Infrastructure.Persistence.Sql;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite store of guild vaults (ADR-085).</summary>
public sealed class SqliteGuildVaultStore : SqlGuildVaultStore
{
    /// <summary>Initializes a new instance of the <see cref="SqliteGuildVaultStore"/> class.</summary>
    /// <param name="factory">Where connections come from.</param>
    public SqliteGuildVaultStore(SqliteConnectionFactory factory)
        : base(new SqliteDatabase(factory))
    {
    }
}
