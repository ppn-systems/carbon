// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite store of achievement progress (ADR-108).</summary>
public sealed class SqliteAchievementStore : SqlAchievementStore
{
    private readonly SqliteConnectionFactory _factory;

    /// <summary>Initializes a new instance of the <see cref="SqliteAchievementStore"/> class.</summary>
    /// <param name="factory">Where connections come from.</param>
    public SqliteAchievementStore(SqliteConnectionFactory factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    /// <inheritdoc/>
    protected override async Task<DbConnection> OpenAsync(CancellationToken ct) =>
        await _factory.OpenAsync(ct).ConfigureAwait(false);

    /// <inheritdoc/>
    protected override object IdValue(Guid id) => id.ToString("D");
}
