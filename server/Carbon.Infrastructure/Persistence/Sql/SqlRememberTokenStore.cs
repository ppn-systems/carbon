// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Nalix.Abstractions.Primitives;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Remember-me token hashes in SQL (table <c>remember_tokens</c>, ADR-037).</summary>
public sealed class SqlRememberTokenStore : IRememberTokenStore
{
    /// <summary>Ends every remembered sign-in of <c>@account</c>; a password change runs it in its own transaction.</summary>
    internal const string RevokeAccountSql = "DELETE FROM remember_tokens WHERE account_id = @account;";

    private const string FindSql = "SELECT account_id, expires_at_ms FROM remember_tokens WHERE token_hash = @hash LIMIT 1;";

    private const string DeleteSql = "DELETE FROM remember_tokens WHERE token_hash = @hash;";

    private readonly SqlDatabase _database;
    private readonly string _insertSql;

    /// <summary>Initializes a new instance of the <see cref="SqlRememberTokenStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlRememberTokenStore(SqlDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _insertSql = $"""
            INSERT INTO remember_tokens (token_hash, account_id, created_at_ms, expires_at_ms)
            VALUES (@hash, @account, @created, @expires);
            DELETE FROM remember_tokens
            WHERE account_id = @account
              AND token_hash NOT IN (
                  SELECT token_hash FROM remember_tokens
                  WHERE account_id = @account
                  ORDER BY created_at_ms DESC, {database.InsertionOrder("token_hash")} DESC
                  LIMIT @keep);
            """;
    }

    /// <inheritdoc/>
    public async Task InsertAsync(RememberTokenRecord record, int keepPerAccount, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentOutOfRangeException.ThrowIfLessThan(keepPerAccount, 1);

        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        // The new row and the drop of the oldest are one change.
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        await SqlStatements.ExecuteAsync(
            conn,
            tx,
            _insertSql,
            ct,
            ("@hash", record.TokenHash.ToByteArray()),
            ("@account", _database.IdValue(record.AccountId)),
            ("@created", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()),
            ("@expires", record.ExpiresAtUtc.ToUnixTimeMilliseconds()),
            ("@keep", keepPerAccount)).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<RememberTokenRecord?> FindAsync(Bytes32 tokenHash, CancellationToken ct = default)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(conn, null, FindSql, ("@hash", tokenHash.ToByteArray()));
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        return await reader.ReadAsync(ct).ConfigureAwait(false)
            ? new RememberTokenRecord(tokenHash, SqlStatements.ReadId(reader, 0), DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(1)))
            : null;
    }

    /// <inheritdoc />
    public async Task<bool> IsStoredAsync(Bytes32 tokenHash, CancellationToken ct = default) =>
        await this.FindAsync(tokenHash, ct).ConfigureAwait(false) is not null;

    /// <inheritdoc/>
    public async Task<bool> DeleteAsync(Bytes32 tokenHash, CancellationToken ct = default) =>
        await _database.ExecuteAsync(DeleteSql, ct, ("@hash", tokenHash.ToByteArray())).ConfigureAwait(false) > 0;

    /// <inheritdoc/>
    public Task<int> RevokeAccountAsync(Guid accountId, CancellationToken ct = default) =>
        _database.ExecuteAsync(RevokeAccountSql, ct, ("@account", _database.IdValue(accountId)));
}
