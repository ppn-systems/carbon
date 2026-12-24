// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Infrastructure.Persistence;
using Carbon.Abstractions.Persistence;
using Nalix.Abstractions.Primitives;
using Carbon.Contracts.Identity;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Friend lists and guilds survive a restart (<c>0029_friends_guilds</c>, ADR-060).</summary>
public sealed class SocialStoreTests
{
    [Theory]
    [OnEachProvider]
    public async Task Store_RoundTripsFriendsAndGuilds_AndDeletes(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = database.Open();
        await stores.Migrator.MigrateAsync().ConfigureAwait(true);
        await stores.Migrator.MigrateAsync().ConfigureAwait(true);
        ISocialStore store = stores.Social;
        Guid ann = Guid.NewGuid();
        Guid bob = Guid.NewGuid();
        Guid cid = Guid.NewGuid();

        await store.AddFriendshipAsync(new FriendRecord(ann, "Ann"), new FriendRecord(bob, "Bob")).ConfigureAwait(true);
        await store.AddFriendshipAsync(new FriendRecord(ann, "Ann"), new FriendRecord(cid, "Cid")).ConfigureAwait(true);
        (await store.LoadFriendsAsync(ann).ConfigureAwait(true)).Should().BeEquivalentTo([new FriendRecord(bob, "Bob"), new FriendRecord(cid, "Cid")]);
        (await store.LoadFriendsAsync(bob).ConfigureAwait(true)).Should().Equal(new FriendRecord(ann, "Ann"));

        await store.RemoveFriendshipAsync(bob, ann).ConfigureAwait(true);
        (await store.LoadFriendsAsync(ann).ConfigureAwait(true)).Should().Equal(new FriendRecord(cid, "Cid"));
        (await store.LoadFriendsAsync(bob).ConfigureAwait(true)).Should().BeEmpty();

        Guid guildId = Guid.NewGuid();
        DateTimeOffset created = DateTimeOffset.FromUnixTimeMilliseconds(1_800_000_000_000);
        List<GuildMemberRecord> members = [new(ann, "Ann", GuildRank.Leader), new(bob, "Bob", GuildRank.Officer)];
        await store.SaveGuildAsync(new GuildRecord(guildId, "Rồng Lửa", "RL", created, members)).ConfigureAwait(true);
        await store.SaveGuildAsync(new GuildRecord(guildId, "Rồng Lửa", "RL", created, [members[0], new(cid, "Cid", GuildRank.Member)], "Boss 20:00")).ConfigureAwait(true);

        GuildRecord loaded = (await store.LoadGuildsAsync().ConfigureAwait(true)).Should().ContainSingle().Subject;
        loaded.GuildId.Should().Be(guildId);
        loaded.Name.Should().Be("Rồng Lửa");
        loaded.Tag.Should().Be("RL");
        loaded.CreatedUtc.Should().Be(created);
        loaded.Notice.Should().Be("Boss 20:00");
        loaded.Members.Should().BeEquivalentTo([new GuildMemberRecord(ann, "Ann", GuildRank.Leader), new GuildMemberRecord(cid, "Cid", GuildRank.Member)]);

        GuildApplicationRecord app = new(guildId, bob, "Bob", created);
        await store.UpsertGuildApplicationAsync(app).ConfigureAwait(true);
        (await store.LoadGuildApplicationsAsync().ConfigureAwait(true)).Should().ContainSingle().Which.CharacterName.Should().Be("Bob");
        await store.DeleteGuildApplicationAsync(guildId, bob).ConfigureAwait(true);
        (await store.LoadGuildApplicationsAsync().ConfigureAwait(true)).Should().BeEmpty();

        await store.UpsertGuildApplicationAsync(app).ConfigureAwait(true);
        await store.DeleteGuildApplicationsForCharacterAsync(bob).ConfigureAwait(true);
        (await store.LoadGuildApplicationsAsync().ConfigureAwait(true)).Should().BeEmpty();

        await store.UpsertGuildApplicationAsync(app).ConfigureAwait(true);
        await store.DeleteGuildAsync(guildId).ConfigureAwait(true);
        (await store.LoadGuildsAsync().ConfigureAwait(true)).Should().BeEmpty();
        (await store.LoadGuildApplicationsAsync().ConfigureAwait(true)).Should().BeEmpty();

        // Verify LEFT JOIN characters loads level, class_id, and last_online_utc when character rows exist.
        Guid dave = Guid.NewGuid();
        Guid account = Guid.NewGuid();
        (await database.Accounts.TryCreateAsync(new AccountRecord(account, "daveacc", "DAVEACC", Bytes32.Zero, [2], DateTimeOffset.UnixEpoch, false))
            .ConfigureAwait(true)).Should().BeTrue();
        CharacterRecord record = new(
            dave, account, "Dave", 3_700UL, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch,
            Class: (HeroArchetypeClass)2, LastOnlineUtcMs: 1_765_000_000_000L);
        (await database.Characters.TryCreateAsync(record).ConfigureAwait(true)).Should().BeTrue();

        await store.AddFriendshipAsync(new FriendRecord(cid, "Cid"), new FriendRecord(dave, "Dave")).ConfigureAwait(true);
        FriendRecord joinedFriend = (await store.LoadFriendsAsync(cid).ConfigureAwait(true)).Should().ContainSingle(f => f.FriendName == "Dave").Subject;
        joinedFriend.Power.Should().Be(3_700UL);
        joinedFriend.ClassId.Should().Be(2);
        joinedFriend.LastOnlineUnixSeconds.Should().Be(1_765_000_000L);
    }
}
