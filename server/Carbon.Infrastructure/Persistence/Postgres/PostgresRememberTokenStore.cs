// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Nalix.Abstractions.Primitives;
using Npgsql;
using NpgsqlTypes;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>PostgreSQL store of remember-me token hashes (<c>remember_tokens</c>, ADR-037).</summary>
public sealed class PostgresRememberTokenStore : IRememberTokenStore
{
    private const string InsertSql = """
        INSERT INTO remember_tokens (token_hash, account_id, created_at_utc, expires_at_utc)
        VALUES (@hash, @account, @created, @expires);
        DELETE FROM remember_tokens
        WHERE account_id = @account
          AND token_hash NOT IN (
              SELECT token_hash FROM remember_tokens
              WHERE account_id = @account
              ORDER BY created_at_utc DESC, token_hash DESC
              LIMIT @keep);
        """;

    private readonly NpgsqlDataSource _dataSource;

    /// <summary>Initializes a new instance of the <see cref="PostgresRememberTokenStore"/> class.</summary>
    /// <param name="dataSource">PostgreSQL data source.</param>
    public PostgresRememberTokenStore(NpgsqlDataSource dataSource) =>
        _dataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));

    /// <inheritdoc/>
    public async Task InsertAsync(RememberTokenRecord record, int keepPerAccount, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentOutOfRangeException.ThrowIfLessThan(keepPerAccount, 1);

        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        NpgsqlCommand cmd = new(InsertSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.Add(new NpgsqlParameter("hash", NpgsqlDbType.Bytea) { Value = record.TokenHash.ToByteArray() });
        _ = cmd.Parameters.Add(new NpgsqlParameter("account", NpgsqlDbType.Uuid) { Value = record.AccountId });
        _ = cmd.Parameters.Add(new NpgsqlParameter("created", NpgsqlDbType.TimestampTz) { Value = DateTimeOffset.UtcNow });
        _ = cmd.Parameters.Add(new NpgsqlParameter("expires", NpgsqlDbType.TimestampTz) { Value = record.ExpiresAtUtc.ToUniversalTime() });
        _ = cmd.Parameters.Add(new NpgsqlParameter("keep", NpgsqlDbType.Integer) { Value = keepPerAccount });
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<RememberTokenRecord?> FindAsync(Bytes32 tokenHash, CancellationToken ct = default)
    {
        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        NpgsqlCommand cmd = new(PersistenceStoreSql.RememberTokenFindSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.Add(new NpgsqlParameter("hash", NpgsqlDbType.Bytea) { Value = tokenHash.ToByteArray() });

        return await PersistenceStoreSql.ReadRememberTokenAsync(cmd, tokenHash, isSqlite: false, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> IsStoredAsync(Bytes32 tokenHash, CancellationToken ct = default) =>
        await this.FindAsync(tokenHash, ct).ConfigureAwait(false) is not null;

    /// <inheritdoc/>
    public async Task<bool> DeleteAsync(Bytes32 tokenHash, CancellationToken ct = default)
    {
        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        NpgsqlCommand cmd = new(PersistenceStoreSql.RememberTokenDeleteSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.Add(new NpgsqlParameter("hash", NpgsqlDbType.Bytea) { Value = tokenHash.ToByteArray() });
        return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false) > 0;
    }

    /// <inheritdoc/>
    public async Task<int> RevokeAccountAsync(Guid accountId, CancellationToken ct = default)
    {
        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        NpgsqlCommand cmd = new(PersistenceStoreSql.RememberTokenRevokeAccountSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.Add(new NpgsqlParameter("account", NpgsqlDbType.Uuid) { Value = accountId });
        return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}
