// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.Data.Tables.Core;
using Nalix.Database;

namespace Carbon.Application.Data.Stores.World;

/// <summary>Server-only gameplay secret store over <c>Nalix.Database</c> (table <c>gameplay_secret</c>, ADR-026).</summary>
public sealed class GameplaySecretStore
{
    private readonly CarbonDatabase _database;

    internal GameplaySecretStore(CarbonDatabase database) => _database = database;

    /// <summary>Returns the persisted gameplay secret, or stores and returns <paramref name="candidate"/> if absent.</summary>
    public Task<byte[]> GetOrCreateAsync(ReadOnlyMemory<byte> candidate, CancellationToken ct = default)
    {
        if (candidate.IsEmpty)
        {
            throw new ArgumentException("The candidate secret must not be empty.", nameof(candidate));
        }

        byte[] candidateBytes = candidate.ToArray();
        return _database.WriteAsync("gameplay_secret", "INSERT", candidateBytes, static (tx, secret) =>
        {
            TableSet<int, GameplaySecret> table = tx.Table<int, GameplaySecret>();
            if (table.TryFindByKey(1, out GameplaySecret existing))
            {
                return [.. existing.Secret];
            }

            _ = table.Insert(new GameplaySecret { Id = 1, Secret = [.. secret] });
            return secret;
        }, ct);
    }
}
