// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Microsoft.Extensions.Caching.Memory;

namespace Carbon.Infrastructure.Persistence.Caching;

/// <summary>
/// Read-through <see cref="IMemoryCache"/> decorator for <see cref="ICharacterStore"/>.
/// </summary>
public sealed class CachedCharacterStore : ICharacterStore
{
    private static readonly MemoryCacheEntryOptions s_entryOptions = new()
    {
        Size = 1,
        SlidingExpiration = TimeSpan.FromMinutes(5),
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(15),
    };

    private readonly ICharacterStore _inner;
    private readonly IMemoryCache _cache;
    private readonly Lock _cacheGate = new();
    private long _writeEpoch;

    /// <summary>
    /// Initializes a new <see cref="CachedCharacterStore"/> wrapping <paramref name="inner"/>.
    /// </summary>
    public CachedCharacterStore(ICharacterStore inner, IMemoryCache cache)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(cache);
        _inner = inner;
        _cache = cache;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CharacterRecord>> ListByAccountAsync(Guid accountId, CancellationToken ct = default)
    {
        if (_cache.TryGetValue(("char:acct", accountId), out IReadOnlyList<CharacterRecord>? cached) && cached is not null)
        {
            return cached;
        }

        long epochBefore = Interlocked.Read(ref _writeEpoch);
        IReadOnlyList<CharacterRecord> records = await _inner.ListByAccountAsync(accountId, ct).ConfigureAwait(false);
        lock (_cacheGate)
        {
            if (Interlocked.Read(ref _writeEpoch) == epochBefore)
            {
                for (int i = 0; i < records.Count; i++)
                {
                    CharacterRecord record = records[i];
                    _ = _cache.Set(("char:id", record.Id), record, s_entryOptions);
                }

                _ = _cache.Set(("char:acct", accountId), records, s_entryOptions);
            }
        }

        return records;
    }

    /// <inheritdoc />
    public async Task<CharacterRecord?> FindByIdAsync(Guid characterId, CancellationToken ct = default)
    {
        if (_cache.TryGetValue(("char:id", characterId), out CharacterRecord? cached) && cached is not null)
        {
            return cached;
        }

        long epochBefore = Interlocked.Read(ref _writeEpoch);
        CharacterRecord? record = await _inner.FindByIdAsync(characterId, ct).ConfigureAwait(false);
        if (record is not null)
        {
            lock (_cacheGate)
            {
                if (Interlocked.Read(ref _writeEpoch) == epochBefore)
                {
                    _ = _cache.Set(("char:id", record.Id), record, s_entryOptions);
                }
            }
        }

        return record;
    }

    /// <inheritdoc />
    public Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default) =>
        _inner.ExistsByNameAsync(name, ct);

    /// <inheritdoc />
    public async Task<bool> TryCreateAsync(CharacterRecord character, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(character);
        bool created = await _inner.TryCreateAsync(character, ct).ConfigureAwait(false);
        if (created)
        {
            lock (_cacheGate)
            {
                _ = Interlocked.Increment(ref _writeEpoch);
                _ = _cache.Set(("char:id", character.Id), character, s_entryOptions);
                _cache.Remove(("char:acct", character.AccountId));
            }
        }

        return created;
    }

    /// <inheritdoc />
    public async Task SaveBatchAsync(IReadOnlyList<CharacterRecord> characters, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(characters);
        await _inner.SaveBatchAsync(characters, ct).ConfigureAwait(false);
        this.Publish(characters);
    }

    /// <summary>
    /// Runs a transaction that writes the character row itself (ADR-085, ADR-086): the record is cached when it commits,
    /// and the old one is dropped when it does not or its outcome is not known.
    /// </summary>
    internal async Task<T> CommitThroughAsync<T>(CharacterRecord? character, Func<Task<T>> commit, Predicate<T> committed)
    {
        bool done = false;
        try
        {
            T result = await commit().ConfigureAwait(false);
            done = committed(result);
            return result;
        }
        finally
        {
            if (character is not null)
            {
                if (done)
                {
                    this.Publish([character]);
                }
                else
                {
                    this.Evict(character);
                }
            }
        }
    }

    /// <summary>Caches records another transaction has just committed.</summary>
    internal void Publish(IReadOnlyList<CharacterRecord> characters)
    {
        lock (_cacheGate)
        {
            _ = Interlocked.Increment(ref _writeEpoch);
            for (int i = 0; i < characters.Count; i++)
            {
                CharacterRecord character = characters[i];
                _ = _cache.Set(("char:id", character.Id), character, s_entryOptions);
                _cache.Remove(("char:acct", character.AccountId));
            }
        }
    }

    /// <summary>Forgets a record whose stored state is not known.</summary>
    internal void Evict(CharacterRecord character)
    {
        lock (_cacheGate)
        {
            _ = Interlocked.Increment(ref _writeEpoch);
            _cache.Remove(("char:id", character.Id));
            _cache.Remove(("char:acct", character.AccountId));
        }
    }
}
