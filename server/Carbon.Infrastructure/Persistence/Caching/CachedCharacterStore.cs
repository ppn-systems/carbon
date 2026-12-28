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
public sealed class CachedCharacterStore : ICharacterStore, ILifeStore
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

    // Records of these may still be saved with their life going on; only the database knows better, so they are read there.
    private readonly HashSet<Guid> _ended = [];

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

    /// <summary>Caches records another transaction has just committed.</summary>
    internal void Publish(IReadOnlyList<CharacterRecord> characters)
    {
        lock (_cacheGate)
        {
            _ = Interlocked.Increment(ref _writeEpoch);
            for (int i = 0; i < characters.Count; i++)
            {
                CharacterRecord character = characters[i];
                if (_ended.Contains(character.Id))
                {
                    _cache.Remove(("char:id", character.Id));
                }
                else
                {
                    _ = _cache.Set(("char:id", character.Id), character, s_entryOptions);
                }

                _cache.Remove(("char:acct", character.AccountId));
            }
        }
    }

    /// <inheritdoc />
    public async Task EndLifeAsync(Guid characterId, Guid accountId, int day, CancellationToken ct = default)
    {
        ILifeStore lives = _inner as ILifeStore ?? throw new NotSupportedException("The store under the cache keeps no lives.");
        lock (_cacheGate)
        {
            _ = _ended.Add(characterId);
        }

        try
        {
            await lives.EndLifeAsync(characterId, accountId, day, ct).ConfigureAwait(false);
        }
        finally
        {
            lock (_cacheGate)
            {
                _ = Interlocked.Increment(ref _writeEpoch);
                _cache.Remove(("char:id", characterId));
                _cache.Remove(("char:acct", accountId));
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
