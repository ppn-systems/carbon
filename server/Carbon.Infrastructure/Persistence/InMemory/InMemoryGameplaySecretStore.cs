// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.InMemory;

/// <summary>In-memory <see cref="IGameplaySecretStore"/> (tests and stores without a database).</summary>
public sealed class InMemoryGameplaySecretStore : IGameplaySecretStore
{
    private readonly Lock _gate = new();
    private byte[]? _secret;

    /// <inheritdoc/>
    public Task<byte[]> GetOrCreateAsync(ReadOnlyMemory<byte> candidate, CancellationToken ct = default)
    {
        if (candidate.IsEmpty)
        {
            throw new ArgumentException("The candidate secret must not be empty.", nameof(candidate));
        }

        lock (_gate)
        {
            _secret ??= candidate.ToArray();
            return Task.FromResult((byte[])_secret.Clone());
        }
    }
}
