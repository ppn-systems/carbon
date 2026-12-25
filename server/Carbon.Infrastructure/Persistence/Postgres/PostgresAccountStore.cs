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

/// <summary>
/// Pure <c>Npgsql</c> account store with zero reflection and Native AOT compatibility.
/// </summary>
public sealed class PostgresAccountStore : IAccountStore
{
    private readonly NpgsqlDataSource _dataSource;

    /// <summary>
    /// Initializes a new instance of the <see cref="PostgresAccountStore"/> class.
    /// </summary>
    /// <param name="dataSource">PostgreSQL data source.</param>
    public PostgresAccountStore(NpgsqlDataSource dataSource) =>
        _dataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));

    /// <inheritdoc/>
    public async Task<AccountRecord?> FindByUsernameAsync(string normalizedUsername, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedUsername);

        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        NpgsqlCommand cmd = new(PersistenceStoreSql.AccountFindSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.Add(new NpgsqlParameter("norm", NpgsqlDbType.Varchar) { Value = normalizedUsername });
        return await PersistenceStoreSql.ReadAccountAsync(cmd, isSqlite: false, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<AccountRecord?> FindByIdAsync(Guid accountId, CancellationToken ct = default)
    {
        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        NpgsqlCommand cmd = new(PersistenceStoreSql.AccountFindByIdSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Uuid) { Value = accountId });
        return await PersistenceStoreSql.ReadAccountAsync(cmd, isSqlite: false, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<bool> TryCreateAsync(AccountRecord account, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(account);

        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        NpgsqlCommand cmd = new(PersistenceStoreSql.AccountInsertSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Uuid) { Value = account.Id });
        _ = cmd.Parameters.Add(new NpgsqlParameter("name", NpgsqlDbType.Varchar) { Value = account.Username });
        _ = cmd.Parameters.Add(new NpgsqlParameter("norm", NpgsqlDbType.Varchar) { Value = account.NormalizedUsername });
        _ = cmd.Parameters.Add(new NpgsqlParameter("hash", NpgsqlDbType.Bytea) { Value = PasswordHashColumn.Write(account.PasswordHash) });
        _ = cmd.Parameters.Add(new NpgsqlParameter("salt", NpgsqlDbType.Bytea) { Value = account.PasswordSalt });
        _ = cmd.Parameters.Add(new NpgsqlParameter("created", NpgsqlDbType.TimestampTz) { Value = account.CreatedAtUtc });
        _ = cmd.Parameters.Add(new NpgsqlParameter("banned", NpgsqlDbType.Boolean) { Value = account.IsBanned });
        _ = cmd.Parameters.Add(new NpgsqlParameter("role", NpgsqlDbType.Varchar) { Value = string.IsNullOrWhiteSpace(account.RoleId) ? "player" : account.RoleId });

        int affected = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        return affected == 1;
    }

    /// <inheritdoc/>
    public async Task<bool> SetBannedAsync(Guid accountId, bool isBanned, CancellationToken ct = default)
    {
        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        NpgsqlCommand cmd = new(PersistenceStoreSql.AccountSetBannedSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Uuid) { Value = accountId });
        _ = cmd.Parameters.Add(new NpgsqlParameter("banned", NpgsqlDbType.Boolean) { Value = isBanned });

        int affected = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        return affected == 1;
    }

    /// <inheritdoc/>
    public async Task<bool> SetRoleAsync(Guid accountId, string roleId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roleId);

        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        NpgsqlCommand cmd = new(PersistenceStoreSql.AccountSetRoleSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Uuid) { Value = accountId });
        _ = cmd.Parameters.Add(new NpgsqlParameter("role", NpgsqlDbType.Varchar) { Value = roleId.Trim() });

        int affected = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        return affected == 1;
    }

    /// <inheritdoc/>
    public async Task<bool> TryChangePasswordAsync(Guid accountId, byte[] expectedSalt, Bytes32 hash, byte[] salt, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(expectedSalt);
        ArgumentNullException.ThrowIfNull(salt);

        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        NpgsqlTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);

        NpgsqlCommand update = new(PersistenceStoreSql.AccountSetPasswordSql, conn, tx);
        await using ConfiguredAsyncDisposable updateScope = update.ConfigureAwait(false);
        _ = update.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Uuid) { Value = accountId });
        _ = update.Parameters.Add(new NpgsqlParameter("hash", NpgsqlDbType.Bytea) { Value = PasswordHashColumn.Write(hash) });
        _ = update.Parameters.Add(new NpgsqlParameter("salt", NpgsqlDbType.Bytea) { Value = salt });
        _ = update.Parameters.Add(new NpgsqlParameter("expected", NpgsqlDbType.Bytea) { Value = expectedSalt });
        if (await update.ExecuteNonQueryAsync(ct).ConfigureAwait(false) != 1)
        {
            return false;
        }

        NpgsqlCommand revoke = new(PersistenceStoreSql.RememberTokenRevokeAccountSql, conn, tx);
        await using ConfiguredAsyncDisposable revokeScope = revoke.ConfigureAwait(false);
        _ = revoke.Parameters.Add(new NpgsqlParameter("account", NpgsqlDbType.Uuid) { Value = accountId });
        _ = await revoke.ExecuteNonQueryAsync(ct).ConfigureAwait(false);

        await tx.CommitAsync(ct).ConfigureAwait(false);
        return true;
    }
}
