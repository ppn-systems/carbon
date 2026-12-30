// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Application.Data.Tables.Identity;
using Nalix.Database;

namespace Carbon.Application.Data.Stores.Identity;

/// <summary>Account persistence over <c>Nalix.Database</c> (table <c>accounts</c>).</summary>
public sealed class AccountStore
{
    private readonly CarbonDatabase _database;

    internal AccountStore(CarbonDatabase database) => _database = database;

    /// <summary>Finds an account by its normalized username.</summary>
    public Task<AccountRecord?> FindByUsernameAsync(string normalizedUsername, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedUsername);
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_database.Read(normalizedUsername, static (snap, norm) =>
            snap.TryFindByUniqueIndex(Account.IndexByNormalizedUsername, norm, out Account row)
                ? ToRecord(in row)
                : null));
    }

    /// <summary>Finds an account by its identifier.</summary>
    public Task<AccountRecord?> FindByIdAsync(Guid accountId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_database.Read(accountId, static (snap, id) =>
            snap.TryFindByKey<Guid, Account>(id, out Account row)
                ? ToRecord(in row)
                : null));
    }

    /// <summary>Finds an account by its identifier directly from storage.</summary>
    public Task<AccountRecord?> FindStoredByIdAsync(Guid accountId, CancellationToken ct = default) =>
        this.FindByIdAsync(accountId, ct);

    /// <summary>Inserts a new account if the normalized username is unclaimed.</summary>
    public Task<bool> TryCreateAsync(AccountRecord account, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(account);
        return _database.WriteAsync("accounts", "INSERT", account, static (tx, acc) =>
        {
            TableSet<Guid, Account> table = tx.Table<Guid, Account>();
            if (table.TryFindByUniqueIndex(Account.IndexByNormalizedUsername, acc.NormalizedUsername, out _) ||
                table.ContainsKey(acc.Id))
            {
                return false;
            }

            _ = table.Insert(new Account
            {
                Id = acc.Id,
                Username = acc.Username,
                NormalizedUsername = acc.NormalizedUsername,
                PasswordVerifier = acc.PasswordVerifier.Stored,
                CreatedAtMs = acc.CreatedAtUtc.ToUnixTimeMilliseconds(),
                IsBanned = acc.IsBanned,
                RoleId = acc.RoleId,
            });
            return true;
        }, ct);
    }

    /// <summary>Updates the ban flag for <paramref name="accountId"/>.</summary>
    public Task<bool> SetBannedAsync(Guid accountId, bool isBanned, CancellationToken ct = default) =>
        _database.WriteAsync("accounts", "UPDATE", (accountId, isBanned), static (tx, state) =>
        {
            TableSet<Guid, Account> table = tx.Table<Guid, Account>();
            if (!table.TryFindByKey(state.accountId, out Account row))
            {
                return false;
            }

            row.IsBanned = state.isBanned;
            return table.Update(in row);
        }, ct);

    /// <summary>Updates the role identifier for <paramref name="accountId"/>.</summary>
    public Task<bool> SetRoleAsync(Guid accountId, string roleId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roleId);
        return _database.WriteAsync("accounts", "UPDATE", (accountId, roleId: roleId.Trim()), static (tx, state) =>
        {
            TableSet<Guid, Account> table = tx.Table<Guid, Account>();
            if (!table.TryFindByKey(state.accountId, out Account row))
            {
                return false;
            }

            row.RoleId = state.roleId;
            return table.Update(in row);
        }, ct);
    }

    /// <summary>Changes the password if <paramref name="expected"/> matches and revokes all remember tokens atomically.</summary>
    public Task<bool> TryChangePasswordAsync(
        Guid accountId, PasswordVerifier expected, PasswordVerifier verifier, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(verifier);

        return _database.WriteAsync("accounts", "UPDATE", (db: _database, accountId, expected: expected.Stored, next: verifier.Stored), static (tx, state) =>
        {
            state.db.ThrowIfTableBlocked("remember_tokens", "DELETE");
            TableSet<Guid, Account> accounts = tx.Table<Guid, Account>();
            if (!accounts.TryFindByKey(state.accountId, out Account row) ||
                !string.Equals(row.PasswordVerifier, state.expected, StringComparison.Ordinal))
            {
                return false;
            }

            row.PasswordVerifier = state.next;
            _ = accounts.Update(in row);
            _ = tx.Table<ulong, RememberToken>().ExecuteDeleteByIndex(RememberToken.IndexByAccountId, state.accountId);
            return true;
        }, ct);
    }

    /// <summary>Upgrades a password verifier hash if <paramref name="expected"/> still matches.</summary>
    public Task<bool> TryRenewPasswordAsync(
        Guid accountId, PasswordVerifier expected, PasswordVerifier renewed, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(renewed);

        return _database.WriteAsync("accounts", "UPDATE", (accountId, expected: expected.Stored, next: renewed.Stored), static (tx, state) =>
        {
            TableSet<Guid, Account> accounts = tx.Table<Guid, Account>();
            if (!accounts.TryFindByKey(state.accountId, out Account row) ||
                !string.Equals(row.PasswordVerifier, state.expected, StringComparison.Ordinal))
            {
                return false;
            }

            row.PasswordVerifier = state.next;
            return accounts.Update(in row);
        }, ct);
    }

    private static AccountRecord ToRecord(in Account row) => new(
        row.Id,
        row.Username,
        row.NormalizedUsername,
        new PasswordVerifier(row.PasswordVerifier),
        DateTimeOffset.FromUnixTimeMilliseconds(row.CreatedAtMs),
        row.IsBanned,
        row.RoleId);
}
