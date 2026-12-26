// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>The world's gameplay secret in SQL (table <c>gameplay_secret</c>, ADR-026).</summary>
public sealed class SqlGameplaySecretStore : IGameplaySecretStore
{
    private const string InsertIfAbsentSql = """
        INSERT INTO gameplay_secret (id, secret, created_at_ms)
        VALUES (1, @secret, @created)
        ON CONFLICT (id) DO NOTHING;
        """;

    private const string SelectSql = "SELECT secret FROM gameplay_secret WHERE id = 1;";

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlGameplaySecretStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlGameplaySecretStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public async Task<byte[]> GetOrCreateAsync(ReadOnlyMemory<byte> candidate, CancellationToken ct = default)
    {
        if (candidate.IsEmpty)
        {
            throw new ArgumentException("The candidate secret must not be empty.", nameof(candidate));
        }

        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        // One transaction, so the secret read back is the one that stays.
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        await SqlStatements.ExecuteAsync(
            conn,
            tx,
            InsertIfAbsentSql,
            ct,
            ("@secret", candidate.ToArray()),
            ("@created", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())).ConfigureAwait(false);

        DbCommand select = SqlStatements.Command(conn, tx, SelectSql);
        await using ConfiguredAsyncDisposable selectScope = select.ConfigureAwait(false);
        byte[] secret = await select.ExecuteScalarAsync(ct).ConfigureAwait(false) as byte[]
            ?? throw new InvalidOperationException("gameplay_secret has no row after insert.");
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return secret;
    }
}
