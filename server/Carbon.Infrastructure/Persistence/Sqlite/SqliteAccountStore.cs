// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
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
        _ = cmd.Parameters.AddWithValue("@hash", PasswordHashColumn.Write(account.PasswordHash));
        _ = cmd.Parameters.AddWithValue("@salt", account.PasswordSalt);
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
}
