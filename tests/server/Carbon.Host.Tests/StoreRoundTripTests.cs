// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Items;
using Carbon.Infrastructure.Persistence;
using Carbon.Progression.Quests;
using FluentAssertions;
using Nalix.Abstractions.Primitives;
using Nalix.Codec.Security.Hashing;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// What a server writes is what it reads after a restart, on every provider, at the edges of each column's type. Reads go
/// through stores that have cached nothing.
/// </summary>
public sealed class StoreRoundTripTests
{
    private static readonly DateTimeOffset s_time = new(2026, 3, 4, 5, 6, 7, 891, TimeSpan.Zero);

    [Theory]
    [OnEachProvider]
    public async Task AccountStore_EveryColumn_IsReadBackAsItWasCreated(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        AccountRecord account = Account("Full") with
        {
            PasswordVerifier = new PasswordVerifier("verifier – Việt"),
            IsBanned = true,
            RoleId = "moderator",
        };

        (await database.Accounts.TryCreateAsync(account).ConfigureAwait(true)).Should().BeTrue();

        (await database.Accounts.FindByIdAsync(account.Id).ConfigureAwait(true))
            .Should().BeEquivalentTo(account, o => o.ComparingByMembers<AccountRecord>());
        (await database.Accounts.FindStoredByIdAsync(account.Id).ConfigureAwait(true))
            .Should().BeEquivalentTo(account, o => o.ComparingByMembers<AccountRecord>());
        (await database.Accounts.FindByUsernameAsync("FULL").ConfigureAwait(true))
            .Should().BeEquivalentTo(account, o => o.ComparingByMembers<AccountRecord>());
    }

    [Theory]
    [OnEachProvider]
    public async Task RememberTokenStore_EveryColumn_IsReadBack(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        AccountRecord account = Account("tokens");
        _ = await stores.Accounts.TryCreateAsync(account).ConfigureAwait(true);
        Bytes32 hash = Keccak256.HashDataToFixed([1, 2, 3]);
        Bytes32 other = Keccak256.HashDataToFixed([4]);
        // An expiry of another time zone: both databases keep the instant.
        RememberTokenRecord record = new(hash, account.Id, new DateTimeOffset(2030, 1, 2, 10, 4, 5, 6, TimeSpan.FromHours(7)));

        await database.RememberTokens.InsertAsync(record, keepPerAccount: 8).ConfigureAwait(true);
        await database.RememberTokens.InsertAsync(record with { TokenHash = other }, keepPerAccount: 8).ConfigureAwait(true);

        RememberTokenRecord? read = await database.RememberTokens.FindAsync(hash).ConfigureAwait(true);
        read!.AccountId.Should().Be(account.Id);
        read.ExpiresAtUtc.Should().Be(record.ExpiresAtUtc);
        read.TokenHash.Should().Be(hash);
        (await database.RememberTokens.IsStoredAsync(hash).ConfigureAwait(true)).Should().BeTrue();
        (await database.RememberTokens.DeleteAsync(hash).ConfigureAwait(true)).Should().BeTrue();
        (await database.RememberTokens.DeleteAsync(hash).ConfigureAwait(true)).Should().BeFalse();
        (await database.RememberTokens.IsStoredAsync(hash).ConfigureAwait(true)).Should().BeFalse();
        (await database.RememberTokens.RevokeAccountAsync(account.Id).ConfigureAwait(true)).Should().Be(1);
    }

    [Theory]
    [OnEachProvider]
    public async Task AccountStore_BanAndRole_AreReadBack(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        AccountRecord account = Account("Mixed");

        (await stores.Accounts.TryCreateAsync(account).ConfigureAwait(true)).Should().BeTrue();
        (await stores.Accounts.TryCreateAsync(Account("Mixed")).ConfigureAwait(true)).Should().BeFalse("the name is taken");
        (await database.Accounts.SetBannedAsync(account.Id, true).ConfigureAwait(true)).Should().BeTrue();
        (await database.Accounts.SetRoleAsync(account.Id, "moderator").ConfigureAwait(true)).Should().BeTrue();
        (await database.Accounts.SetBannedAsync(Guid.NewGuid(), true).ConfigureAwait(true)).Should().BeFalse();

        AccountRecord? read = await database.Accounts.FindByUsernameAsync("MIXED").ConfigureAwait(true);
        read.Should().BeEquivalentTo(account with { IsBanned = true, RoleId = "moderator" }, o => o.ComparingByMembers<AccountRecord>());
    }

    [Theory]
    [OnEachProvider]
    public async Task CharacterStore_EveryField_IsReadBack(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        AccountRecord account = Account("owner");
        _ = await stores.Accounts.TryCreateAsync(account).ConfigureAwait(true);
        CharacterRecord created = new(
            Guid.NewGuid(), account.Id, "Aria", 100UL, TestLooks.Human, 1.5f, -2.25f, 40f, 50f, 3, [1, 2, 3], s_time);

        (await database.Characters.TryCreateAsync(created).ConfigureAwait(true)).Should().BeTrue();
        (await database.Characters.TryCreateAsync(created with { Id = Guid.NewGuid(), Name = "ARIA" }).ConfigureAwait(true))
            .Should().BeFalse("names differ by more than their case");
        (await database.Characters.ExistsByNameAsync("aRiA").ConfigureAwait(true)).Should().BeTrue();

        CharacterRecord saved = created with
        {
            Power = long.MaxValue,
            PositionX = float.MaxValue,
            PositionY = float.MinValue,
            InventoryBlob = [0, 255, 0, 128],
            Potential = long.MaxValue,
            CurrentMana = 1f,
            MaxMana = 2f,
            CurrentStamina = 3f,
            MaxStamina = 4f,
            Class = HeroArchetypeClass.Ranger,
            Flags = (CharacterTraits)ulong.MaxValue,
            ProgressionBlob = [7, 0, 7],
            Gold = long.MaxValue,
            Diamonds = long.MaxValue - 1,
            WalletSequence = ulong.MaxValue,
            DiamondPity = int.MaxValue,
            NeedsFood = 11f,
            NeedsMalnutrition = 12f,
            NeedsRest = 14f,
            StatusEffects = "poison:3;'quoted' – Việt",
            WorldId = "overworld",
            ReturnWorldId = "caverns",
            ReturnPositionX = 9f,
            ReturnPositionY = 8f,
            HasReturnPosition = true,
            LastOnlineUtcMs = long.MaxValue,
            Quest = new CharacterQuest(65_535, Accepted: true, Progress: long.MaxValue, Hidden: true, QuestId: "first_boss"),
            Pets = [1, 0, 0, 0],
            Shrines = new CharacterShrines(20_123, "1,2;-3,4"),
        };
        await database.Characters.SaveBatchAsync([saved]).ConfigureAwait(true);

        CharacterRecord? read = await database.Characters.FindByIdAsync(created.Id).ConfigureAwait(true);
        read.Should().BeEquivalentTo(saved, o => o.ComparingByMembers<CharacterRecord>());
        (await database.Characters.ListByAccountAsync(account.Id).ConfigureAwait(true)).Should().ContainSingle()
            .Which.Should().BeEquivalentTo(saved, o => o.ComparingByMembers<CharacterRecord>());

        // The insert names every column too.
        CharacterRecord second = saved with { Id = Guid.NewGuid(), Name = "Bryn", SelectedHotbarSlot = 7, UpdatedAtUtc = s_time.AddDays(1) };
        (await database.Characters.TryCreateAsync(second).ConfigureAwait(true)).Should().BeTrue();
        (await database.Characters.FindByIdAsync(second.Id).ConfigureAwait(true))
            .Should().BeEquivalentTo(second, o => o.ComparingByMembers<CharacterRecord>());
        (await database.Characters.ListByAccountAsync(account.Id).ConfigureAwait(true)).Select(c => c.Name).Should().Equal("Aria", "Bryn");
    }

    [Theory]
    [OnEachProvider]
    public async Task ChunkDeltaStore_SavedTwice_KeepsTheLatestOfEachWorld(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        ChunkDeltaRecord first = new(int.MinValue, int.MaxValue, 1U, 1, [1], s_time);
        ChunkDeltaRecord second = first with { Revision = uint.MaxValue, GeneratorVersion = ushort.MaxValue, Payload = [], UpdatedAtUtc = s_time.AddDays(1) };
        ChunkDeltaRecord elsewhere = first with { WorldId = "skyhaven" };

        await stores.ChunkDeltas.SaveBatchAsync([first, elsewhere]).ConfigureAwait(true);
        await stores.ChunkDeltas.SaveBatchAsync([second]).ConfigureAwait(true);

        using PersistenceStores restarted = database.Open();
        (await restarted.ChunkDeltas.LoadAllAsync().ConfigureAwait(true))
            .Should().BeEquivalentTo([second, elsewhere], o => o.ComparingByMembers<ChunkDeltaRecord>());
    }

    [Theory]
    [OnEachProvider]
    public async Task TraderStockStore_SavedTwice_KeepsTheLatest(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        TraderStockRecord latest = new(long.MinValue, long.MaxValue, [9, 0]);

        await stores.TraderStocks.SaveBatchAsync([new TraderStockRecord(long.MinValue, 1L, [1]), new TraderStockRecord(2L, 2L, [])])
            .ConfigureAwait(true);
        await stores.TraderStocks.SaveBatchAsync([latest]).ConfigureAwait(true);

        using PersistenceStores restarted = database.Open();
        (await restarted.TraderStocks.LoadAllAsync().ConfigureAwait(true))
            .Should().BeEquivalentTo([latest, new TraderStockRecord(2L, 2L, [])], o => o.ComparingByMembers<TraderStockRecord>());
    }

    [Theory]
    [OnEachProvider]
    public async Task BuildPermissionStore_GrantAndRevoke_AreReadBack(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);

        await stores.BuildPermissions.GrantAsync(ulong.MaxValue, 2UL).ConfigureAwait(true);
        await stores.BuildPermissions.GrantAsync(ulong.MaxValue, 2UL).ConfigureAwait(true);
        await stores.BuildPermissions.GrantAsync(3UL, 4UL).ConfigureAwait(true);
        await stores.BuildPermissions.RevokeAsync(3UL, 4UL).ConfigureAwait(true);
        await stores.BuildPermissions.RevokeAsync(5UL, 6UL).ConfigureAwait(true);

        using PersistenceStores restarted = database.Open();
        (await restarted.BuildPermissions.LoadAllAsync().ConfigureAwait(true)).Should().Equal((ulong.MaxValue, 2UL));
    }

    [Theory]
    [OnEachProvider]
    public async Task BountyStore_UpsertAndExpiry_AreReadBack(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        Guid character = await CharacterAsync(stores).ConfigureAwait(true);
        BountyProgressRecord latest = new(character, 20, 2, BountySlotState.Accepted, ushort.MaxValue);

        await stores.Bounties.UpsertAsync(new BountyProgressRecord(character, 19, 0, BountySlotState.Available, 1)).ConfigureAwait(true);
        await stores.Bounties.UpsertAsync(latest with { State = BountySlotState.Available, Progress = 1 }).ConfigureAwait(true);
        await stores.Bounties.UpsertAsync(latest).ConfigureAwait(true);
        await stores.Bounties.DeleteBeforeDayAsync(20).ConfigureAwait(true);

        using PersistenceStores restarted = database.Open();
        (await restarted.Bounties.LoadBoardAsync(character, 20).ConfigureAwait(true)).Should().Equal(latest);
        await restarted.Bounties.UpsertAsync(latest with { State = BountySlotState.Available }).ConfigureAwait(true);
        (await restarted.Bounties.LoadBoardAsync(character, 19).ConfigureAwait(true)).Should().BeEmpty();
    }

    [Theory]
    [OnEachProvider]
    public async Task BountyStore_Expiry_KeepsTheWholeBoardThatHoldsAContract(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        Guid character = await CharacterAsync(stores).ConfigureAwait(true);
        BountyProgressRecord[] held =
        [
            new(character, 5, 0, BountySlotState.Available, 0),
            new(character, 5, 2, BountySlotState.Accepted, 3),
            new(character, 5, 255, BountySlotState.Available, 2),
        ];
        foreach (BountyProgressRecord row in held)
        {
            await stores.Bounties.UpsertAsync(row).ConfigureAwait(true);
        }

        await stores.Bounties.UpsertAsync(new BountyProgressRecord(character, 4, 1, BountySlotState.Available, 0)).ConfigureAwait(true);
        await stores.Bounties.UpsertAsync(new BountyProgressRecord(character, 6, 1, BountySlotState.Available, 0)).ConfigureAwait(true);
        await stores.Bounties.DeleteBeforeDayAsync(int.MaxValue).ConfigureAwait(true);

        using PersistenceStores restarted = database.Open();
        (await restarted.Bounties.LoadBoardAsync(character, 6).ConfigureAwait(true)).Should().Equal(held);
        await restarted.Bounties.UpsertAsync(held[1] with { State = BountySlotState.Available }).ConfigureAwait(true);
        (await restarted.Bounties.LoadBoardAsync(character, 6).ConfigureAwait(true)).Should().BeEmpty();
        (await restarted.Bounties.LoadBoardAsync(character, 4).ConfigureAwait(true)).Should().BeEmpty();
    }

    [Theory]
    [OnEachProvider]
    public async Task TreasureHuntStore_UpsertAndDelete_AreReadBack(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        Guid character = await CharacterAsync(stores).ConfigureAwait(true);
        TreasureHuntRecord latest = new(character, byte.MaxValue, "skyhaven", int.MinValue, int.MaxValue, -1, 1);

        await stores.TreasureHunts.UpsertAsync(latest with { Tier = 1, WorldId = "overworld" }).ConfigureAwait(true);
        await stores.TreasureHunts.UpsertAsync(latest).ConfigureAwait(true);

        using PersistenceStores restarted = database.Open();
        (await restarted.TreasureHunts.LoadAsync(character).ConfigureAwait(true)).Should().Be(latest);
        await restarted.TreasureHunts.DeleteAsync(character).ConfigureAwait(true);
        using PersistenceStores again = database.Open();
        (await again.TreasureHunts.LoadAsync(character).ConfigureAwait(true)).Should().BeNull();
    }

    [Theory]
    [OnEachProvider]
    public async Task CodexStore_SavedTwice_KeepsEveryColumnOfTheLatest(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        Guid character = await CharacterAsync(stores).ConfigureAwait(true);
        CharacterCodexRecord latest = new(character, [7, 0, 255], uint.MaxValue, [1, 0], s_time);

        await stores.Codex.UpsertAsync(new CharacterCodexRecord(character, [], 1U, [9], s_time)).ConfigureAwait(true);
        DateTimeOffset before = DateTimeOffset.UtcNow;
        await stores.Codex.UpsertAsync(latest).ConfigureAwait(true);

        using PersistenceStores restarted = database.Open();
        CharacterCodexRecord read = (await restarted.Codex.LoadAsync(character).ConfigureAwait(true))!;
        read.Should().BeEquivalentTo(latest, o => o.ComparingByMembers<CharacterCodexRecord>().Excluding(r => r.UpdatedAtUtc));
        // The store stamps the row itself, whatever the record says.
        read.UpdatedAtUtc.Should().BeCloseTo(before, TimeSpan.FromMinutes(1));
    }

    [Theory]
    [OnEachProvider]
    public async Task Stores_StampTheTimeOfTheWrite(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        Guid character = await CharacterAsync(stores).ConfigureAwait(true);
        DateTimeOffset before = DateTimeOffset.UtcNow.AddSeconds(-1);

        await stores.TraderStocks.SaveBatchAsync([new TraderStockRecord(1L, 1L, [1])]).ConfigureAwait(true);
        await stores.BuildPermissions.GrantAsync(1UL, 2UL).ConfigureAwait(true);
        _ = await stores.GameplaySecrets.GetOrCreateAsync(new byte[] { 1 }).ConfigureAwait(true);
        _ = await stores.WorldSettings.GetOrCreateAsync(new WorldSettingsRecord(1UL, 1f, 1f)).ConfigureAwait(true);
        await stores.ChatModeration.SaveAsync(new ChatModerationRecord(character, ["Ann"], s_time, 1)).ConfigureAwait(true);
        await stores.Bounties.UpsertAsync(new BountyProgressRecord(character, 1, 1, BountySlotState.Accepted, 1)).ConfigureAwait(true);

        foreach ((string table, string column) in new[]
        {
            ("trader_stock", "updated_at_utc"),
            ("build_permissions", "updated_at_utc"),
            ("gameplay_secret", "created_at_utc"),
            ("world_settings", "created_at_utc"),
            ("chat_moderation", "updated_at_utc"),
            ("character_bounties", "updated_at_utc"),
        })
        {
            // SQLite and chat moderation keep Unix milliseconds; PostgreSQL otherwise keeps TIMESTAMPTZ.
            object? value = await database.ValueAsync($"SELECT {column} FROM {table};").ConfigureAwait(true);
            DateTimeOffset written = value is DateTime stamp ? new DateTimeOffset(stamp) : DateTimeOffset.FromUnixTimeMilliseconds((long)value!);
            written.Should().BeOnOrAfter(before, table).And.BeOnOrBefore(DateTimeOffset.UtcNow.AddSeconds(1), table);
        }
    }

    private static AccountRecord Account(string username) =>
        new(Guid.NewGuid(), username, username.ToUpperInvariant(), new PasswordVerifier(string.Empty), s_time, IsBanned: false);

    private static async Task<Guid> CharacterAsync(PersistenceStores stores)
    {
        AccountRecord account = Account("owner");
        _ = await stores.Accounts.TryCreateAsync(account).ConfigureAwait(true);
        CharacterRecord character = new(Guid.NewGuid(), account.Id, "Owner", 100UL, TestLooks.Human, 0f, 0f, 1f, 1f, 0, [], s_time);
        (await stores.Characters.TryCreateAsync(character).ConfigureAwait(true)).Should().BeTrue();
        return character.Id;
    }
}
