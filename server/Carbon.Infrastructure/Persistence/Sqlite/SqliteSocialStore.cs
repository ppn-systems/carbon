// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite store of friend lists and guilds (ADR-060). Ids are stored as text.</summary>
public sealed class SqliteSocialStore : SqlSocialStore
{
    private readonly SqliteConnectionFactory _factory;

    /// <summary>Initializes a new instance of the <see cref="SqliteSocialStore"/> class.</summary>
    /// <param name="factory">SQLite connection factory.</param>
    public SqliteSocialStore(SqliteConnectionFactory factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    /// <inheritdoc/>
    protected override async Task<DbConnection> OpenAsync(CancellationToken ct) =>
        await _factory.OpenAsync(ct).ConfigureAwait(false);

    /// <inheritdoc/>
    protected override object IdValue(Guid id) => id.ToString("D");
}
