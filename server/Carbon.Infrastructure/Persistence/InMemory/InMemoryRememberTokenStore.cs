// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Nalix.Abstractions.Primitives;

namespace Carbon.Infrastructure.Persistence.InMemory;

/// <summary>
/// In-memory <see cref="IRememberTokenStore"/> (tests and stores without a database). Lookups scan with the constant-time
/// <see cref="Bytes32"/> equality, like a database index lookup by hash would match.
/// </summary>
public sealed class InMemoryRememberTokenStore : IRememberTokenStore
{
    private readonly Lock _gate = new();
    private readonly List<RememberTokenRecord> _tokens = [];

    /// <summary>Gets the number of stored tokens.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _tokens.Count;
            }
        }
    }

    /// <summary>Returns a snapshot of the stored records (tests inspect what is persisted).</summary>
    /// <returns>The stored records, oldest first.</returns>
    public IReadOnlyList<RememberTokenRecord> Snapshot()
    {
        lock (_gate)
        {
            return [.. _tokens];
        }
    }

    /// <inheritdoc/>
    public Task InsertAsync(RememberTokenRecord record, int keepPerAccount, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentOutOfRangeException.ThrowIfLessThan(keepPerAccount, 1);
        lock (_gate)
        {
            _ = _tokens.RemoveAll(t => t.TokenHash == record.TokenHash);
            _tokens.Add(record);

            int kept = 0;
            for (int i = _tokens.Count - 1; i >= 0; i--)
            {
                if (_tokens[i].AccountId == record.AccountId && ++kept > keepPerAccount)
                {
                    _tokens.RemoveAt(i);
                }
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<RememberTokenRecord?> FindAsync(Bytes32 tokenHash, CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_tokens.Find(t => t.TokenHash == tokenHash));
        }
    }

    /// <inheritdoc />
    public async Task<bool> IsStoredAsync(Bytes32 tokenHash, CancellationToken ct = default) =>
        await this.FindAsync(tokenHash, ct).ConfigureAwait(false) is not null;

    /// <inheritdoc/>
    public Task<bool> DeleteAsync(Bytes32 tokenHash, CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_tokens.RemoveAll(t => t.TokenHash == tokenHash) > 0);
        }
    }

    /// <inheritdoc/>
    public Task<int> RevokeAccountAsync(Guid accountId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_tokens.RemoveAll(t => t.AccountId == accountId));
        }
    }
}
