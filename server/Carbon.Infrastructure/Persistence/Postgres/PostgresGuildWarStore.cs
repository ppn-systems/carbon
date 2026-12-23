// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>PostgreSQL store of guild war results (ADR-097).</summary>
public sealed class PostgresGuildWarStore : SqlGuildWarStore
{
    private readonly NpgsqlDataSource _dataSource;

    /// <summary>Initializes a new instance of the <see cref="PostgresGuildWarStore"/> class.</summary>
    /// <param name="dataSource">Where connections come from.</param>
    public PostgresGuildWarStore(NpgsqlDataSource dataSource) =>
        _dataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));

    /// <inheritdoc/>
    protected override async Task<DbConnection> OpenAsync(CancellationToken ct) =>
        await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);

    /// <inheritdoc/>
    protected override object IdValue(Guid id) => id;
}
