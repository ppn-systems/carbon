// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Microsoft.Extensions.Caching.Memory;

namespace Carbon.Infrastructure.Persistence.Caching;

/// <summary>
/// Owns the bounded <see cref="IMemoryCache"/> shared across persistence read-through decorators.
/// </summary>
public sealed class PersistenceMemoryCache : IDisposable
{
    /// <summary>
    /// Default upper bound on cached persistence entries.
    /// </summary>
    public const long DefaultSizeLimit = 50_000;

    private readonly MemoryCache _cache;

    /// <summary>
    /// Initializes a new bounded <see cref="PersistenceMemoryCache"/> instance.
    /// </summary>
    public PersistenceMemoryCache(long sizeLimit = DefaultSizeLimit)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sizeLimit);
        _cache = new MemoryCache(new MemoryCacheOptions
        {
            SizeLimit = sizeLimit,
        });
    }

    /// <summary>
    /// Gets the underlying <see cref="IMemoryCache"/> instance.
    /// </summary>
    public IMemoryCache Cache => _cache;

    /// <inheritdoc />
    public void Dispose() => _cache.Dispose();
}
