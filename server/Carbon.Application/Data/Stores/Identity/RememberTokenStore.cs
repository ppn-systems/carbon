// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Data.Tables.Identity;
using Nalix.Abstractions.Primitives;
using Nalix.Database;

namespace Carbon.Application.Data.Stores.Identity;

/// <summary>Remember-me token hashes over <c>Nalix.Database</c> (table <c>remember_tokens</c>, ADR-037).</summary>
public sealed class RememberTokenStore
{
    private readonly CarbonDatabase _database;

    internal RememberTokenStore(CarbonDatabase database) => _database = database;

    /// <summary>Inserts a token hash and prunes older tokens for the same account beyond <paramref name="keepPerAccount"/>.</summary>
    public Task InsertAsync(RememberTokenRecord record, int keepPerAccount, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentOutOfRangeException.ThrowIfLessThan(keepPerAccount, 1);

        long createdAtMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        return _database.WriteAsync("remember_tokens", "INSERT", (record, keepPerAccount, createdAtMs), static (tx, state) =>
        {
            TableSet<ulong, RememberToken> table = tx.Table<ulong, RememberToken>();
            _ = table.Insert(new RememberToken
            {
                TokenHash = state.record.TokenHash,
                AccountId = state.record.AccountId,
                CreatedAtMs = state.createdAtMs,
                ExpiresAtMs = state.record.ExpiresAtUtc.ToUnixTimeMilliseconds(),
            });

            List<RememberToken> owned = [];
            foreach (RememberToken row in table.QueryIndex(RememberToken.IndexByAccountId, state.record.AccountId))
            {
                owned.Add(row);
            }

            if (owned.Count <= state.keepPerAccount)
            {
                return;
            }

            owned.Sort(static (a, b) =>
            {
                int cmp = b.CreatedAtMs.CompareTo(a.CreatedAtMs);
                return cmp != 0 ? cmp : b.Id.CompareTo(a.Id);
            });

            for (int i = state.keepPerAccount; i < owned.Count; i++)
            {
                _ = table.Delete(owned[i].Id);
            }
        }, ct);
    }

    /// <summary>Finds a stored remember token by its SHA-256 hash.</summary>
    public Task<RememberTokenRecord?> FindAsync(Bytes32 tokenHash, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_database.Read(tokenHash, static (snap, hash) =>
            snap.TryFindByUniqueIndex(RememberToken.IndexByTokenHash, hash, out RememberToken row)
                ? new RememberTokenRecord(hash, row.AccountId, DateTimeOffset.FromUnixTimeMilliseconds(row.ExpiresAtMs))
                : null));
    }

    /// <summary>Returns whether a token hash is currently stored.</summary>
    public async Task<bool> IsStoredAsync(Bytes32 tokenHash, CancellationToken ct = default) =>
        await this.FindAsync(tokenHash, ct).ConfigureAwait(false) is not null;

    /// <summary>Deletes a single remember token by hash.</summary>
    public Task<bool> DeleteAsync(Bytes32 tokenHash, CancellationToken ct = default) =>
        _database.WriteAsync("remember_tokens", "DELETE", tokenHash, static (tx, hash) =>
        {
            TableSet<ulong, RememberToken> table = tx.Table<ulong, RememberToken>();
            return table.TryFindByUniqueIndex(RememberToken.IndexByTokenHash, hash, out RememberToken row) &&
                   table.Delete(row.Id);
        }, ct);

    /// <summary>Revokes every remember token belonging to <paramref name="accountId"/>.</summary>
    public Task<int> RevokeAccountAsync(Guid accountId, CancellationToken ct = default) =>
        _database.WriteAsync("remember_tokens", "DELETE", accountId, static (tx, id) =>
            tx.Table<ulong, RememberToken>().ExecuteDeleteByIndex(RememberToken.IndexByAccountId, id), ct);
}
