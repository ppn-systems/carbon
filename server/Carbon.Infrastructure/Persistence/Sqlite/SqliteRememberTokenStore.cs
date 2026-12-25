// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Microsoft.Data.Sqlite;
using Nalix.Abstractions.Primitives;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite store of remember-me token hashes (<c>remember_tokens</c>, ADR-037).</summary>
public sealed class SqliteRememberTokenStore : IRememberTokenStore
{
    private const string InsertSql = """
        INSERT INTO remember_tokens (token_hash, account_id, created_at_utc, expires_at_utc)
        VALUES (@hash, @account, @created, @expires);
        DELETE FROM remember_tokens
        WHERE account_id = @account
          AND token_hash NOT IN (
              SELECT token_hash FROM remember_tokens
              WHERE account_id = @account
              ORDER BY created_at_utc DESC, rowid DESC
              LIMIT @keep);
        """;

    private readonly SqliteConnectionFactory _factory;

    /// <summary>Initializes a new instance of the <see cref="SqliteRememberTokenStore"/> class.</summary>
    /// <param name="factory">SQLite connection factory.</param>
    public SqliteRememberTokenStore(SqliteConnectionFactory factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    /// <inheritdoc/>
    public async Task InsertAsync(RememberTokenRecord record, int keepPerAccount, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentOutOfRangeException.ThrowIfLessThan(keepPerAccount, 1);

        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        SqliteTransaction tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);

        SqliteCommand cmd = new(InsertSql, conn, tx);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        cmd.Parameters.Add("@hash", SqliteType.Blob).Value = record.TokenHash.ToByteArray();
        _ = cmd.Parameters.AddWithValue("@account", record.AccountId.ToString("D"));
        _ = cmd.Parameters.AddWithValue("@created", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        _ = cmd.Parameters.AddWithValue("@expires", record.ExpiresAtUtc.ToUnixTimeMilliseconds());
        _ = cmd.Parameters.AddWithValue("@keep", (long)keepPerAccount);
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);

        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<RememberTokenRecord?> FindAsync(Bytes32 tokenHash, CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        SqliteCommand cmd = new(PersistenceStoreSql.RememberTokenFindSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        cmd.Parameters.Add("@hash", SqliteType.Blob).Value = tokenHash.ToByteArray();

        return await PersistenceStoreSql.ReadRememberTokenAsync(cmd, tokenHash, isSqlite: true, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> IsStoredAsync(Bytes32 tokenHash, CancellationToken ct = default) =>
        await this.FindAsync(tokenHash, ct).ConfigureAwait(false) is not null;

    /// <inheritdoc/>
    public async Task<bool> DeleteAsync(Bytes32 tokenHash, CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        SqliteCommand cmd = new(PersistenceStoreSql.RememberTokenDeleteSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        cmd.Parameters.Add("@hash", SqliteType.Blob).Value = tokenHash.ToByteArray();
        return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false) > 0;
    }

    /// <inheritdoc/>
    public async Task<int> RevokeAccountAsync(Guid accountId, CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        SqliteCommand cmd = new(PersistenceStoreSql.RememberTokenRevokeAccountSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@account", accountId.ToString("D"));
        return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}
