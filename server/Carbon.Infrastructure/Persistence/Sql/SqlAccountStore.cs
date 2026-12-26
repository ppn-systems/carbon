// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Accounts in SQL (table <c>accounts</c>).</summary>
public sealed class SqlAccountStore : IAccountStore
{
    private const string FindByUsernameSql = """
        SELECT id, username, normalized_username, password_verifier, created_at_ms, is_banned, role_id
        FROM accounts
        WHERE normalized_username = @norm
        LIMIT 1;
        """;

    private const string FindByIdSql = """
        SELECT id, username, normalized_username, password_verifier, created_at_ms, is_banned, role_id
        FROM accounts
        WHERE id = @id
        LIMIT 1;
        """;

    private const string InsertSql = """
        INSERT INTO accounts (id, username, normalized_username, password_verifier, created_at_ms, is_banned, role_id)
        VALUES (@id, @name, @norm, @verifier, @created, @banned, @role)
        ON CONFLICT (normalized_username) DO NOTHING;
        """;

    private const string SetBannedSql = "UPDATE accounts SET is_banned = @banned WHERE id = @id;";

    private const string SetRoleSql = "UPDATE accounts SET role_id = @role WHERE id = @id;";

    private const string SetPasswordSql =
        "UPDATE accounts SET password_verifier = @verifier WHERE id = @id AND password_verifier = @expected;";

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlAccountStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlAccountStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public Task<AccountRecord?> FindByUsernameAsync(string normalizedUsername, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedUsername);
        return this.FindAsync(FindByUsernameSql, ct, ("@norm", normalizedUsername));
    }

    /// <inheritdoc/>
    public Task<AccountRecord?> FindByIdAsync(Guid accountId, CancellationToken ct = default) =>
        this.FindAsync(FindByIdSql, ct, ("@id", _database.IdValue(accountId)));

    /// <inheritdoc/>
    public Task<AccountRecord?> FindStoredByIdAsync(Guid accountId, CancellationToken ct = default) => this.FindByIdAsync(accountId, ct);

    /// <inheritdoc/>
    public async Task<bool> TryCreateAsync(AccountRecord account, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(account);
        return await _database.ExecuteAsync(
            InsertSql,
            ct,
            ("@id", _database.IdValue(account.Id)),
            ("@name", account.Username),
            ("@norm", account.NormalizedUsername),
            ("@verifier", account.PasswordVerifier.Stored),
            ("@created", account.CreatedAtUtc.ToUnixTimeMilliseconds()),
            ("@banned", account.IsBanned),
            ("@role", account.RoleId)).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc/>
    public async Task<bool> SetBannedAsync(Guid accountId, bool isBanned, CancellationToken ct = default) =>
        await _database.ExecuteAsync(SetBannedSql, ct, ("@id", _database.IdValue(accountId)), ("@banned", isBanned))
            .ConfigureAwait(false) == 1;

    /// <inheritdoc/>
    public async Task<bool> SetRoleAsync(Guid accountId, string roleId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roleId);
        return await _database.ExecuteAsync(SetRoleSql, ct, ("@id", _database.IdValue(accountId)), ("@role", roleId.Trim()))
            .ConfigureAwait(false) == 1;
    }

    /// <inheritdoc/>
    public async Task<bool> TryChangePasswordAsync(Guid accountId, PasswordVerifier expected, PasswordVerifier verifier, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(verifier);

        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);

        // The new password and the end of every remembered sign-in are one change.
        if (await SqlStatements.ExecuteAsync(conn, tx, SetPasswordSql, ct, this.PasswordParameters(accountId, expected, verifier)).ConfigureAwait(false) != 1)
        {
            return false;
        }

        _ = await SqlStatements.ExecuteAsync(conn, tx, SqlRememberTokenStore.RevokeAccountSql, ct, ("@account", _database.IdValue(accountId)))
            .ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> TryRenewPasswordAsync(Guid accountId, PasswordVerifier expected, PasswordVerifier renewed, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(renewed);
        return await _database.ExecuteAsync(SetPasswordSql, ct, this.PasswordParameters(accountId, expected, renewed))
            .ConfigureAwait(false) == 1;
    }

    private (string Name, object Value)[] PasswordParameters(Guid accountId, PasswordVerifier expected, PasswordVerifier verifier) =>
        [("@id", _database.IdValue(accountId)), ("@verifier", verifier.Stored), ("@expected", expected.Stored)];

    private Task<AccountRecord?> FindAsync(string sql, CancellationToken ct, params (string Name, object Value)[] parameters) =>
        _database.FirstAsync<AccountRecord>(sql, ReadAccount, ct, parameters);

    private static AccountRecord ReadAccount(DbDataReader reader) => new(
        reader.ReadId(0),
        reader.GetString(1),
        reader.GetString(2),
        new PasswordVerifier(reader.GetString(3)),
        DateTimeOffset.FromUnixTimeMilliseconds(reader.Number(4)),
        reader.GetBoolean(5),
        reader.GetString(6));
}
