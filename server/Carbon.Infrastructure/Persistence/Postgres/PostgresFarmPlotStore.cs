// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Npgsql;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>PostgreSQL store of farm plots (ADR-103).</summary>
public sealed class PostgresFarmPlotStore : SqlFarmPlotStore
{
    private readonly NpgsqlDataSource _dataSource;

    /// <summary>Initializes a new instance of the <see cref="PostgresFarmPlotStore"/> class.</summary>
    public PostgresFarmPlotStore(NpgsqlDataSource dataSource) =>
        _dataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));

    /// <inheritdoc/>
    protected override async Task<DbConnection> OpenAsync(CancellationToken ct) =>
        await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);

    /// <inheritdoc/>
    protected override object IdValue(Guid id) => id;

    /// <inheritdoc/>
    protected override object TimeValue(DateTimeOffset value) => value;

    /// <inheritdoc/>
    protected override Task WriteCharacterAsync(DbConnection conn, DbTransaction tx, CharacterRecord character, CancellationToken ct) =>
        this.WriteCharactersAsync(conn, tx, [character], ct);

    /// <inheritdoc/>
    protected override Task WriteCharactersAsync(
        DbConnection conn, DbTransaction tx, IReadOnlyList<CharacterRecord> characters, CancellationToken ct) =>
        characters.Count == 0
            ? Task.CompletedTask
            : PostgresCharacterStore.WriteBatchAsync((NpgsqlConnection)conn, (NpgsqlTransaction)tx, characters, requireRows: false, ct);
}
