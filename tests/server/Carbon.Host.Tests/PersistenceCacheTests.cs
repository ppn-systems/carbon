// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Infrastructure.Persistence.Caching;
using FluentAssertions;
using Nalix.Abstractions.Primitives;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class PersistenceCacheTests
{
    private static readonly DateTimeOffset s_fixedUtc = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task AccountStore_FindByUsername_CachesHitAndWarmsIdLookup()
    {
        Guid accountId = Guid.NewGuid();
        AccountRecord record = new(
            accountId,
            "Hero",
            "hero",
            new PasswordVerifier(string.Empty),
            s_fixedUtc,
            false);

        RecordingAccountStore inner = new(record);
        using PersistenceMemoryCache cache = new();
        CachedAccountStore store = new(inner, cache.Cache);

        AccountRecord? first = await store.FindByUsernameAsync("hero");
        AccountRecord? second = await store.FindByUsernameAsync("hero");
        AccountRecord? byId = await store.FindByIdAsync(accountId);

        _ = first.Should().BeSameAs(record);
        _ = second.Should().BeSameAs(record);
        _ = byId.Should().BeSameAs(record);
        _ = inner.FindByUsernameCalls.Should().Be(1);
        _ = inner.FindByIdCalls.Should().Be(0);
    }

    [Fact]
    public async Task AccountStore_NullMiss_IsNotCached()
    {
        RecordingAccountStore inner = new(null);
        using PersistenceMemoryCache cache = new();
        CachedAccountStore store = new(inner, cache.Cache);

        AccountRecord? first = await store.FindByUsernameAsync("missing");
        AccountRecord? second = await store.FindByUsernameAsync("missing");
        AccountRecord? byIdFirst = await store.FindByIdAsync(Guid.NewGuid());
        AccountRecord? byIdSecond = await store.FindByIdAsync(Guid.NewGuid());

        _ = first.Should().BeNull();
        _ = second.Should().BeNull();
        _ = byIdFirst.Should().BeNull();
        _ = byIdSecond.Should().BeNull();
        _ = inner.FindByUsernameCalls.Should().Be(2);
        _ = inner.FindByIdCalls.Should().Be(2);
    }

    [Fact]
    public async Task AccountStore_TryCreate_WarmsBothCacheKeys()
    {
        Guid accountId = Guid.NewGuid();
        AccountRecord record = new(
            accountId,
            "Alice",
            "alice",
            new PasswordVerifier(string.Empty),
            s_fixedUtc,
            false);

        RecordingAccountStore inner = new(null);
        using PersistenceMemoryCache cache = new();
        CachedAccountStore store = new(inner, cache.Cache);

        bool created = await store.TryCreateAsync(record);
        AccountRecord? byUsername = await store.FindByUsernameAsync("alice");
        AccountRecord? byId = await store.FindByIdAsync(accountId);

        _ = created.Should().BeTrue();
        _ = byUsername.Should().BeSameAs(record);
        _ = byId.Should().BeSameAs(record);
        _ = inner.TryCreateCalls.Should().Be(1);
        _ = inner.FindByUsernameCalls.Should().Be(0);
        _ = inner.FindByIdCalls.Should().Be(0);
    }

    [Fact]
    public async Task CharacterStore_ListByAccount_WarmsRosterAndCharacterById()
    {
        Guid accountId = Guid.NewGuid();
        Guid charId = Guid.NewGuid();
        CharacterRecord character = new(charId, accountId, "Knight", 1, default, 10, 20, 100f, 100f, 0, [], s_fixedUtc);

        RecordingCharacterStore inner = new([character]);
        using PersistenceMemoryCache cache = new();
        CachedCharacterStore store = new(inner, cache.Cache);

        IReadOnlyList<CharacterRecord> firstList = await store.ListByAccountAsync(accountId);
        IReadOnlyList<CharacterRecord> secondList = await store.ListByAccountAsync(accountId);
        CharacterRecord? byId = await store.FindByIdAsync(charId);

        _ = firstList.Should().ContainSingle().Which.Should().BeSameAs(character);
        _ = secondList.Should().ContainSingle().Which.Should().BeSameAs(character);
        _ = byId.Should().BeSameAs(character);
        _ = inner.ListByAccountCalls.Should().Be(1);
        _ = inner.FindByIdCalls.Should().Be(0);
    }

    [Fact]
    public async Task CharacterStore_TryCreateAndSaveBatch_UpdateCharacterAndInvalidateRoster()
    {
        Guid accountId = Guid.NewGuid();
        Guid charId = Guid.NewGuid();
        CharacterRecord initial = new(charId, accountId, "Mage", 1, default, 0, 0, 80f, 80f, 0, [], s_fixedUtc);
        CharacterRecord updated = initial with { Power = 2_000UL };

        RecordingCharacterStore inner = new([]);
        using PersistenceMemoryCache cache = new();
        CachedCharacterStore store = new(inner, cache.Cache);

        // Prime empty roster cache.
        IReadOnlyList<CharacterRecord> emptyRoster = await store.ListByAccountAsync(accountId);
        _ = emptyRoster.Should().BeEmpty();
        _ = inner.ListByAccountCalls.Should().Be(1);

        // TryCreate warms char:id and invalidates char:acct.
        bool created = await store.TryCreateAsync(initial);
        _ = created.Should().BeTrue();
        _ = (await store.FindByIdAsync(charId)).Should().BeSameAs(initial);
        _ = inner.FindByIdCalls.Should().Be(0);

        IReadOnlyList<CharacterRecord> rosterAfterCreate = await store.ListByAccountAsync(accountId);
        _ = rosterAfterCreate.Should().ContainSingle().Which.Should().BeSameAs(initial);
        _ = inner.ListByAccountCalls.Should().Be(2);

        // SaveBatch refreshes char:id and invalidates char:acct.
        await store.SaveBatchAsync([updated]);
        _ = (await store.FindByIdAsync(charId)).Should().BeSameAs(updated);
        _ = inner.FindByIdCalls.Should().Be(0);

        IReadOnlyList<CharacterRecord> rosterAfterSave = await store.ListByAccountAsync(accountId);
        _ = rosterAfterSave.Should().ContainSingle().Which.Power.Should().Be(2_000UL);
        _ = inner.ListByAccountCalls.Should().Be(3);
    }

    [Fact]
    public async Task RememberTokenStore_CachesFindEvictsOldestAndDeletes()
    {
        Guid accountId = Guid.NewGuid();
        Bytes32 hash1 = CreateTokenHash(1);
        Bytes32 hash2 = CreateTokenHash(2);
        Bytes32 hash3 = CreateTokenHash(3);

        RememberTokenRecord token1 = new(hash1, accountId, s_fixedUtc.AddDays(7));
        RememberTokenRecord token2 = new(hash2, accountId, s_fixedUtc.AddDays(7));
        RememberTokenRecord token3 = new(hash3, accountId, s_fixedUtc.AddDays(7));

        RecordingRememberTokenStore inner = new();
        using PersistenceMemoryCache cache = new();
        CachedRememberTokenStore store = new(inner, cache.Cache);

        await store.InsertAsync(token1, keepPerAccount: 2);
        await store.InsertAsync(token2, keepPerAccount: 2);

        // Cache hit for token1 and token2.
        _ = (await store.FindAsync(hash1)).Should().BeSameAs(token1);
        _ = (await store.FindAsync(hash2)).Should().BeSameAs(token2);
        _ = inner.FindCalls.Should().Be(0);

        // Inserting token3 with keepPerAccount = 2 evicts hash1 from cache.
        await store.InsertAsync(token3, keepPerAccount: 2);
        _ = (await store.FindAsync(hash3)).Should().BeSameAs(token3);
        _ = (await store.FindAsync(hash2)).Should().BeSameAs(token2);
        _ = inner.FindCalls.Should().Be(0);

        _ = (await store.FindAsync(hash1)).Should().BeNull();
        _ = inner.FindCalls.Should().Be(1);

        // Deleting token2 invalidates it from cache.
        bool deleted = await store.DeleteAsync(hash2);
        _ = deleted.Should().BeTrue();
        _ = (await store.FindAsync(hash2)).Should().BeNull();
        _ = inner.FindCalls.Should().Be(2);
    }

    [Fact]
    public async Task RememberTokenStore_DeleteRemovedToken_DoesNotEvictLiveTokenOnNextInsert()
    {
        Guid accountId = Guid.NewGuid();
        Bytes32 hash1 = CreateTokenHash(11);
        Bytes32 hash2 = CreateTokenHash(12);
        Bytes32 hash3 = CreateTokenHash(13);

        RememberTokenRecord token1 = new(hash1, accountId, s_fixedUtc.AddDays(7));
        RememberTokenRecord token2 = new(hash2, accountId, s_fixedUtc.AddDays(7));
        RememberTokenRecord token3 = new(hash3, accountId, s_fixedUtc.AddDays(7));

        RecordingRememberTokenStore inner = new();
        using PersistenceMemoryCache cache = new();
        CachedRememberTokenStore store = new(inner, cache.Cache);

        await store.InsertAsync(token1, keepPerAccount: 2);
        await store.InsertAsync(token2, keepPerAccount: 2);
        _ = (await store.DeleteAsync(hash2)).Should().BeTrue();

        // Inserting token3 should keep token1 cached (only 2 live tokens exist: token1 and token3).
        await store.InsertAsync(token3, keepPerAccount: 2);

        _ = (await store.FindAsync(hash1)).Should().BeSameAs(token1);
        _ = (await store.FindAsync(hash3)).Should().BeSameAs(token3);
        _ = inner.FindCalls.Should().Be(0);
    }

    [Fact]
    public async Task RememberTokenStore_BoundsTrackedAccounts_AndCleansUpOnDelete()
    {
        RecordingRememberTokenStore inner = new();
        using PersistenceMemoryCache cache = new();
        CachedRememberTokenStore store = new(inner, cache.Cache, maxTrackedAccounts: 3);

        List<Bytes32> hashes = [];
        for (byte i = 1; i <= 6; i++)
        {
            Bytes32 hash = CreateTokenHash((byte)(100 + i));
            hashes.Add(hash);
            await store.InsertAsync(new RememberTokenRecord(hash, Guid.NewGuid(), s_fixedUtc.AddDays(7)), keepPerAccount: 2);
        }

        _ = store.TrackedAccountCount.Should().BeLessThanOrEqualTo(3);

        for (int i = 0; i < hashes.Count; i++)
        {
            _ = await store.DeleteAsync(hashes[i]);
        }

        _ = store.TrackedAccountCount.Should().Be(0);
    }

    [Fact]
    public async Task RememberTokenStore_FindRacingWithDelete_DoesNotResurrectRevokedToken()
    {
        Guid accountId = Guid.NewGuid();
        Bytes32 hash = CreateTokenHash(55);
        RememberTokenRecord token = new(hash, accountId, s_fixedUtc.AddDays(7));
        TaskCompletionSource<RememberTokenRecord?> findGate = new(TaskCreationOptions.RunContinuationsAsynchronously);

        GatedRememberTokenStore inner = new(token, findGate.Task);
        using PersistenceMemoryCache cache = new();
        CachedRememberTokenStore store = new(inner, cache.Cache);

        Task<RememberTokenRecord?> inFlightFind = store.FindAsync(hash);
        await inner.FindEntered.ConfigureAwait(true);

        _ = (await store.DeleteAsync(hash).ConfigureAwait(true)).Should().BeTrue();
        findGate.SetResult(token);
        _ = await inFlightFind.ConfigureAwait(true);

        RememberTokenRecord? afterDelete = await store.FindAsync(hash).ConfigureAwait(true);
        _ = afterDelete.Should().BeNull("a concurrent DeleteAsync must prevent the stale FindAsync result from resurrecting the revoked token in cache");
        _ = inner.FindCalls.Should().Be(2);
    }

    [Fact]
    public async Task RememberTokenStore_ColdFind_TracksLoadedTokenForKeepPerAccountEviction()
    {
        Guid accountId = Guid.NewGuid();
        Bytes32 hash1 = CreateTokenHash(61);
        Bytes32 hash2 = CreateTokenHash(62);
        RememberTokenRecord token1 = new(hash1, accountId, s_fixedUtc.AddDays(7));
        RememberTokenRecord token2 = new(hash2, accountId, s_fixedUtc.AddDays(7));

        RecordingRememberTokenStore inner = new();
        await inner.InsertAsync(token1, keepPerAccount: 1);

        using PersistenceMemoryCache cache = new();
        CachedRememberTokenStore store = new(inner, cache.Cache);

        // Cold FindAsync loads token1 and must register it in the account's tracking bucket.
        _ = (await store.FindAsync(hash1)).Should().BeSameAs(token1);
        _ = inner.FindCalls.Should().Be(1);

        // Inserting token2 with keepPerAccount = 1 must evict token1 from cache too.
        await store.InsertAsync(token2, keepPerAccount: 1);
        _ = (await store.FindAsync(hash1)).Should().BeNull();
        _ = inner.FindCalls.Should().Be(2);
    }

    [Fact]
    public async Task RememberTokenStore_TrimTrackedAccounts_ProtectedAccountAtHeadDoesNotBlockTrimming()
    {
        RecordingRememberTokenStore inner = new();
        using PersistenceMemoryCache cache = new();
        CachedRememberTokenStore store = new(inner, cache.Cache, maxTrackedAccounts: 2);

        Guid headAccount = Guid.NewGuid();
        Guid other1 = Guid.NewGuid();
        Guid other2 = Guid.NewGuid();

        await store.InsertAsync(new RememberTokenRecord(CreateTokenHash(71), headAccount, s_fixedUtc.AddDays(7)), keepPerAccount: 2);
        await store.InsertAsync(new RememberTokenRecord(CreateTokenHash(72), other1, s_fixedUtc.AddDays(7)), keepPerAccount: 2);
        await store.InsertAsync(new RememberTokenRecord(CreateTokenHash(73), other2, s_fixedUtc.AddDays(7)), keepPerAccount: 2);

        // Re-inserting for headAccount makes headAccount protected while at the head of the queue.
        Guid other3 = Guid.NewGuid();
        await store.InsertAsync(new RememberTokenRecord(CreateTokenHash(74), headAccount, s_fixedUtc.AddDays(7)), keepPerAccount: 2);
        await store.InsertAsync(new RememberTokenRecord(CreateTokenHash(75), other3, s_fixedUtc.AddDays(7)), keepPerAccount: 2);
        await store.InsertAsync(new RememberTokenRecord(CreateTokenHash(76), headAccount, s_fixedUtc.AddDays(7)), keepPerAccount: 2);

        _ = store.TrackedAccountCount.Should().BeLessThanOrEqualTo(2);
    }

    [Fact]
    public async Task CharacterStore_SlowFindRacingWithSaveBatch_DoesNotOverwriteNewerCachedRecord()
    {
        Guid accountId = Guid.NewGuid();
        Guid charId = Guid.NewGuid();
        CharacterRecord stale = new(charId, accountId, "Knight", 1, default, 0f, 0f, 100f, 100f, 0, [], s_fixedUtc);
        CharacterRecord updated = stale with { Power = 9_000UL };
        TaskCompletionSource<CharacterRecord?> findGate = new(TaskCreationOptions.RunContinuationsAsynchronously);

        GatedCharacterStore inner = new(findGate.Task);
        using PersistenceMemoryCache cache = new();
        CachedCharacterStore store = new(inner, cache.Cache);

        Task<CharacterRecord?> inFlightFind = store.FindByIdAsync(charId);
        await inner.FindEntered.ConfigureAwait(true);

        await store.SaveBatchAsync([updated]).ConfigureAwait(true);
        findGate.SetResult(stale);
        _ = await inFlightFind.ConfigureAwait(true);

        CharacterRecord? current = await store.FindByIdAsync(charId).ConfigureAwait(true);
        _ = current.Should().BeSameAs(updated);
    }

    private static Bytes32 CreateTokenHash(byte seed)
    {
        Span<byte> bytes = stackalloc byte[32];
        bytes.Fill(seed);
        return new Bytes32(bytes);
    }

    private sealed class RecordingAccountStore : IAccountStore
    {
        private AccountRecord? _record;

        public RecordingAccountStore(AccountRecord? initial) => this._record = initial;

        public Task<bool> TryChangePasswordAsync(Guid accountId, PasswordVerifier expected, PasswordVerifier verifier, CancellationToken ct = default) =>
            this.TryRenewPasswordAsync(accountId, expected, verifier, ct);

        public Task<bool> TryRenewPasswordAsync(Guid accountId, PasswordVerifier expected, PasswordVerifier renewed, CancellationToken ct = default)
        {
            this._record = this._record! with { PasswordVerifier = renewed };
            return Task.FromResult(true);
        }

        public int FindByUsernameCalls { get; private set; }
        public int FindByIdCalls { get; private set; }
        public int TryCreateCalls { get; private set; }

        public Task<AccountRecord?> FindByUsernameAsync(string normalizedUsername, CancellationToken ct = default)
        {
            this.FindByUsernameCalls++;
            return Task.FromResult(
                this._record is not null && this._record.NormalizedUsername == normalizedUsername
                    ? this._record
                    : null);
        }

        public Task<AccountRecord?> FindByIdAsync(Guid accountId, CancellationToken ct = default)
        {
            this.FindByIdCalls++;
            return Task.FromResult(
                this._record is not null && this._record.Id == accountId
                    ? this._record
                    : null);
        }

        public Task<AccountRecord?> FindStoredByIdAsync(Guid accountId, CancellationToken ct = default) => this.FindByIdAsync(accountId, ct);

        public Task<bool> TryCreateAsync(AccountRecord account, CancellationToken ct = default)
        {
            this.TryCreateCalls++;
            this._record = account;
            return Task.FromResult(true);
        }

        public Task<bool> SetBannedAsync(Guid accountId, bool isBanned, CancellationToken ct = default)
        {
            if (this._record is null || this._record.Id != accountId)
            {
                return Task.FromResult(false);
            }

            this._record = this._record with { IsBanned = isBanned };
            return Task.FromResult(true);
        }

        public Task<bool> SetRoleAsync(Guid accountId, string roleId, CancellationToken ct = default)
        {
            if (this._record is null || this._record.Id != accountId)
            {
                return Task.FromResult(false);
            }

            this._record = this._record with { RoleId = roleId };
            return Task.FromResult(true);
        }
    }

    private sealed class RecordingCharacterStore : ICharacterStore
    {
        private readonly Dictionary<Guid, CharacterRecord> _records = [];

        public RecordingCharacterStore(IEnumerable<CharacterRecord> initial)
        {
            foreach (CharacterRecord record in initial)
            {
                this._records[record.Id] = record;
            }
        }

        public int ListByAccountCalls { get; private set; }
        public int FindByIdCalls { get; private set; }

        public Task<IReadOnlyList<CharacterRecord>> ListByAccountAsync(Guid accountId, CancellationToken ct = default)
        {
            this.ListByAccountCalls++;
            List<CharacterRecord> list = [];
            foreach (CharacterRecord record in this._records.Values)
            {
                if (record.AccountId == accountId)
                {
                    list.Add(record);
                }
            }

            return Task.FromResult<IReadOnlyList<CharacterRecord>>(list);
        }

        public Task<CharacterRecord?> FindByIdAsync(Guid characterId, CancellationToken ct = default)
        {
            this.FindByIdCalls++;
            return Task.FromResult(this._records.GetValueOrDefault(characterId));
        }

        public Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default)
        {
            foreach (CharacterRecord record in this._records.Values)
            {
                if (string.Equals(record.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return Task.FromResult(true);
                }
            }

            return Task.FromResult(false);
        }

        public Task<bool> TryCreateAsync(CharacterRecord character, CancellationToken ct = default)
        {
            bool added = this._records.TryAdd(character.Id, character);
            return Task.FromResult(added);
        }

        public Task SaveBatchAsync(IReadOnlyList<CharacterRecord> characters, CancellationToken ct = default)
        {
            for (int i = 0; i < characters.Count; i++)
            {
                CharacterRecord character = characters[i];
                this._records[character.Id] = character;
            }

            return Task.CompletedTask;
        }
    }

    private sealed class RecordingRememberTokenStore : IRememberTokenStore
    {
        private readonly Dictionary<Bytes32, RememberTokenRecord> _tokens = [];
        private readonly Dictionary<Guid, Queue<Bytes32>> _byAccount = [];

        public int FindCalls { get; private set; }

        public Task InsertAsync(RememberTokenRecord record, int keepPerAccount, CancellationToken ct = default)
        {
            this._tokens[record.TokenHash] = record;
            if (!this._byAccount.TryGetValue(record.AccountId, out Queue<Bytes32>? queue))
            {
                queue = new Queue<Bytes32>();
                this._byAccount[record.AccountId] = queue;
            }

            queue.Enqueue(record.TokenHash);
            while (queue.Count > keepPerAccount && queue.TryDequeue(out Bytes32 evicted))
            {
                _ = this._tokens.Remove(evicted);
            }

            return Task.CompletedTask;
        }

        public Task<RememberTokenRecord?> FindAsync(Bytes32 tokenHash, CancellationToken ct = default)
        {
            this.FindCalls++;
            return Task.FromResult(this._tokens.GetValueOrDefault(tokenHash));
        }

        public Task<bool> IsStoredAsync(Bytes32 tokenHash, CancellationToken ct = default) => Task.FromResult(false);

        public Task<bool> DeleteAsync(Bytes32 tokenHash, CancellationToken ct = default)
            => Task.FromResult(this._tokens.Remove(tokenHash));

        public Task<int> RevokeAccountAsync(Guid accountId, CancellationToken ct = default)
        {
            if (!this._byAccount.TryGetValue(accountId, out Queue<Bytes32>? queue))
            {
                return Task.FromResult(0);
            }

            int removed = 0;
            while (queue.TryDequeue(out Bytes32 hash))
            {
                if (this._tokens.Remove(hash))
                {
                    removed++;
                }
            }

            return Task.FromResult(removed);
        }
    }

    private sealed class GatedRememberTokenStore(RememberTokenRecord initial, Task<RememberTokenRecord?> findResult) : IRememberTokenStore
    {
        private readonly TaskCompletionSource _findEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private RememberTokenRecord? _stored = initial;

        public Task FindEntered => _findEntered.Task;

        public int FindCalls { get; private set; }

        public Task InsertAsync(RememberTokenRecord record, int keepPerAccount, CancellationToken ct = default)
        {
            _stored = record;
            return Task.CompletedTask;
        }

        public Task<RememberTokenRecord?> FindAsync(Bytes32 tokenHash, CancellationToken ct = default)
        {
            this.FindCalls++;
            if (this.FindCalls == 1)
            {
                _ = _findEntered.TrySetResult();
                return findResult;
            }

            return Task.FromResult(_stored is not null && _stored.TokenHash == tokenHash ? _stored : null);
        }

        public Task<bool> IsStoredAsync(Bytes32 tokenHash, CancellationToken ct = default) => Task.FromResult(false);

        public Task<bool> DeleteAsync(Bytes32 tokenHash, CancellationToken ct = default)
        {
            bool existed = _stored is not null && _stored.TokenHash == tokenHash;
            if (existed)
            {
                _stored = null;
            }

            return Task.FromResult(existed);
        }

        public Task<int> RevokeAccountAsync(Guid accountId, CancellationToken ct = default)
        {
            if (_stored is null || _stored.AccountId != accountId)
            {
                return Task.FromResult(0);
            }

            _stored = null;
            return Task.FromResult(1);
        }
    }

    private sealed class GatedCharacterStore(Task<CharacterRecord?> findResult) : ICharacterStore
    {
        private readonly TaskCompletionSource _findEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _findCalls;

        public Task FindEntered => _findEntered.Task;

        public Task<IReadOnlyList<CharacterRecord>> ListByAccountAsync(Guid accountId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<CharacterRecord>>([]);

        public Task<CharacterRecord?> FindByIdAsync(Guid characterId, CancellationToken ct = default)
        {
            _findCalls++;
            if (_findCalls == 1)
            {
                _ = _findEntered.TrySetResult();
                return findResult;
            }

            return Task.FromResult<CharacterRecord?>(null);
        }

        public Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default) =>
            Task.FromResult(false);

        public Task<bool> TryCreateAsync(CharacterRecord character, CancellationToken ct = default) =>
            Task.FromResult(true);

        public Task SaveBatchAsync(IReadOnlyList<CharacterRecord> characters, CancellationToken ct = default) =>
            Task.CompletedTask;
    }
}
