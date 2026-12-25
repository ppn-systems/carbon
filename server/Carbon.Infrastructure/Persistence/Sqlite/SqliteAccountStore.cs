// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Microsoft.Data.Sqlite;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>
/// Pure SQLite account store using explicit parameterized commands and ordinal <see cref="SqliteDataReader"/> reads.
/// </summary>
public sealed class SqliteAccountStore : IAccountStore
{
    private readonly SqliteConnectionFactory _factory;

    /// <summary>
    /// Initializes a new instance of the <see cref="SqliteAccountStore"/> class.
    /// </summary>
    /// <param name="factory">SQLite connection factory.</param>
    public SqliteAccountStore(SqliteConnectionFactory factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    /// <inheritdoc/>
    public async Task<AccountRecord?> FindByUsernameAsync(string normalizedUsername, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedUsername);

        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        SqliteCommand cmd = new(PersistenceStoreSql.AccountFindSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@norm", normalizedUsername);
        return await PersistenceStoreSql.ReadAccountAsync(cmd, isSqlite: true, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<AccountRecord?> FindByIdAsync(Guid accountId, CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        SqliteCommand cmd = new(PersistenceStoreSql.AccountFindByIdSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@id", accountId.ToString("D"));
        return await PersistenceStoreSql.ReadAccountAsync(cmd, isSqlite: true, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<AccountRecord?> FindStoredByIdAsync(Guid accountId, CancellationToken ct = default) => this.FindByIdAsync(accountId, ct);

    /// <inheritdoc/>
    public async Task<bool> TryCreateAsync(AccountRecord account, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(account);

        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        SqliteCommand cmd = new(PersistenceStoreSql.AccountInsertSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@id", account.Id.ToString("D"));
        _ = cmd.Parameters.AddWithValue("@name", account.Username);
        _ = cmd.Parameters.AddWithValue("@norm", account.NormalizedUsername);
        _ = cmd.Parameters.AddWithValue("@verifier", account.PasswordVerifier.Stored);
        _ = cmd.Parameters.AddWithValue("@created", account.CreatedAtUtc.ToUnixTimeMilliseconds());
        _ = cmd.Parameters.AddWithValue("@banned", account.IsBanned ? 1L : 0L);
        _ = cmd.Parameters.AddWithValue("@role", string.IsNullOrWhiteSpace(account.RoleId) ? "player" : account.RoleId);

        int affected = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        return affected == 1;
    }

    /// <inheritdoc/>
    public async Task<bool> SetBannedAsync(Guid accountId, bool isBanned, CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        SqliteCommand cmd = new(PersistenceStoreSql.AccountSetBannedSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@id", accountId.ToString("D"));
        _ = cmd.Parameters.AddWithValue("@banned", isBanned ? 1L : 0L);

        int affected = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        return affected == 1;
    }

    /// <inheritdoc/>
    public async Task<bool> SetRoleAsync(Guid accountId, string roleId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roleId);

        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        SqliteCommand cmd = new(PersistenceStoreSql.AccountSetRoleSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@id", accountId.ToString("D"));
        _ = cmd.Parameters.AddWithValue("@role", roleId.Trim());

        int affected = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        return affected == 1;
    }

    /// <inheritdoc/>
    public async Task<bool> TryChangePasswordAsync(Guid accountId, PasswordVerifier expected, PasswordVerifier verifier, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(verifier);

        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        SqliteTransaction tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);

        if (!await WriteVerifierAsync(conn, tx, accountId, expected, verifier, ct).ConfigureAwait(false))
        {
            return false;
        }

        SqliteCommand revoke = new(PersistenceStoreSql.RememberTokenRevokeAccountSql, conn, tx);
        await using ConfiguredAsyncDisposable revokeScope = revoke.ConfigureAwait(false);
        _ = revoke.Parameters.AddWithValue("@account", accountId.ToString("D"));
        _ = await revoke.ExecuteNonQueryAsync(ct).ConfigureAwait(false);

        await tx.CommitAsync(ct).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> TryRenewPasswordAsync(Guid accountId, PasswordVerifier expected, PasswordVerifier renewed, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(renewed);

        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        return await WriteVerifierAsync(conn, null, accountId, expected, renewed, ct).ConfigureAwait(false);
    }

    private static async Task<bool> WriteVerifierAsync(
        SqliteConnection conn,
        SqliteTransaction? tx,
        Guid accountId,
        PasswordVerifier expected,
        PasswordVerifier verifier,
        CancellationToken ct)
    {
        SqliteCommand update = new(PersistenceStoreSql.AccountSetPasswordSql, conn, tx);
        await using ConfiguredAsyncDisposable updateScope = update.ConfigureAwait(false);
        _ = update.Parameters.AddWithValue("@id", accountId.ToString("D"));
        _ = update.Parameters.AddWithValue("@verifier", verifier.Stored);
        _ = update.Parameters.AddWithValue("@expected", expected.Stored);
        return await update.ExecuteNonQueryAsync(ct).ConfigureAwait(false) == 1;
    }
}
