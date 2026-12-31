// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.Social.Friends;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Social.Guilds;
using Carbon.Social.Guilds;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Friend lists and guilds survive a restart (ADR-060).</summary>
public sealed class SocialStoreTests
{
    [Fact]
    public async Task Store_RoundTripsFriendsAndGuilds_AndDeletes()
    {
        using TestDatabase database = TestDatabase.Create();
        using CarbonDatabase stores = database.Open();
        (FriendStore friends, GuildStore guilds, GuildApplicationStore applications) = stores.Social;
        AccountRecord parentAccount = new(Guid.NewGuid(), "social_acc", "SOCIAL_ACC", new PasswordVerifier(string.Empty), DateTimeOffset.UnixEpoch, IsBanned: false);
        (await stores.Accounts.TryCreateAsync(parentAccount).ConfigureAwait(true)).Should().BeTrue();
        Guid ann = Guid.NewGuid();
        Guid bob = Guid.NewGuid();
        Guid cid = Guid.NewGuid();
        foreach ((Guid id, string name) in new[] { (ann, "Ann"), (bob, "Bob"), (cid, "Cid") })
        {
            (await stores.Characters.TryCreateAsync(new CharacterRecord(id, parentAccount.Id, name, 100UL, TestLooks.Human, 0f, 0f, 1f, 1f, 0, [], DateTimeOffset.UnixEpoch, Class: (HeroArchetypeClass)0xFF)).ConfigureAwait(true)).Should().BeTrue();
        }

        await friends.AddFriendshipAsync(new FriendRecord(ann, "Ann"), new FriendRecord(bob, "Bob")).ConfigureAwait(true);
        await friends.AddFriendshipAsync(new FriendRecord(ann, "Ann"), new FriendRecord(cid, "Cid")).ConfigureAwait(true);
        (await friends.LoadFriendsAsync(ann).ConfigureAwait(true)).Should().BeEquivalentTo([new FriendRecord(bob, "Bob"), new FriendRecord(cid, "Cid")]);
        (await friends.LoadFriendsAsync(bob).ConfigureAwait(true)).Should().Equal(new FriendRecord(ann, "Ann"));

        await friends.RemoveFriendshipAsync(bob, ann).ConfigureAwait(true);
        (await friends.LoadFriendsAsync(ann).ConfigureAwait(true)).Should().Equal(new FriendRecord(cid, "Cid"));
        (await friends.LoadFriendsAsync(bob).ConfigureAwait(true)).Should().BeEmpty();

        Guid guildId = Guid.NewGuid();
        DateTimeOffset created = DateTimeOffset.FromUnixTimeMilliseconds(1_800_000_000_000);
        List<GuildMember> members = [new(ann, "Ann", GuildRank.Leader), new(bob, "Bob", GuildRank.Officer)];
        await guilds.SaveGuildAsync(new GuildRecord(guildId, "Rồng Lửa", "RL", created, members)).ConfigureAwait(true);
        await guilds.SaveGuildAsync(new GuildRecord(guildId, "Rồng Lửa", "RL", created, [members[0], new(cid, "Cid", GuildRank.Member)], "Boss 20:00")).ConfigureAwait(true);

        GuildRecord loaded = (await guilds.LoadGuildsAsync().ConfigureAwait(true)).Should().ContainSingle().Subject;
        loaded.GuildId.Should().Be(guildId);
        loaded.Name.Should().Be("Rồng Lửa");
        loaded.Tag.Should().Be("RL");
        loaded.CreatedUtc.Should().Be(created);
        loaded.Notice.Should().Be("Boss 20:00");
        loaded.Members.Should().BeEquivalentTo([new GuildMember(ann, "Ann", GuildRank.Leader), new GuildMember(cid, "Cid", GuildRank.Member)]);

        GuildApplicationRecord app = new(guildId, bob, "Bob", created);
        await applications.UpsertGuildApplicationAsync(app).ConfigureAwait(true);
        (await applications.LoadGuildApplicationsAsync().ConfigureAwait(true)).Should().ContainSingle().Which.CharacterName.Should().Be("Bob");
        await applications.DeleteGuildApplicationAsync(guildId, bob).ConfigureAwait(true);
        (await applications.LoadGuildApplicationsAsync().ConfigureAwait(true)).Should().BeEmpty();

        await applications.UpsertGuildApplicationAsync(app).ConfigureAwait(true);
        await applications.DeleteGuildApplicationsForCharacterAsync(bob).ConfigureAwait(true);
        (await applications.LoadGuildApplicationsAsync().ConfigureAwait(true)).Should().BeEmpty();

        await applications.UpsertGuildApplicationAsync(app).ConfigureAwait(true);
        await guilds.DeleteGuildAsync(guildId).ConfigureAwait(true);
        (await guilds.LoadGuildsAsync().ConfigureAwait(true)).Should().BeEmpty();
        (await applications.LoadGuildApplicationsAsync().ConfigureAwait(true)).Should().BeEmpty();

        // Verify LEFT JOIN characters loads level, class_id, and last_online_utc when character rows exist.
        Guid dave = Guid.NewGuid();
        Guid account = Guid.NewGuid();
        (await database.Accounts.TryCreateAsync(new AccountRecord(account, "daveacc", "DAVEACC", new PasswordVerifier(string.Empty), DateTimeOffset.UnixEpoch, false))
            .ConfigureAwait(true)).Should().BeTrue();
        CharacterRecord record = new(
            dave, account, "Dave", 3_700UL, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch,
            Class: (HeroArchetypeClass)2, LastOnlineUtcMs: 1_765_000_000_000L);
        (await database.Characters.TryCreateAsync(record).ConfigureAwait(true)).Should().BeTrue();

        await friends.AddFriendshipAsync(new FriendRecord(cid, "Cid"), new FriendRecord(dave, "Dave")).ConfigureAwait(true);
        FriendRecord joinedFriend = (await friends.LoadFriendsAsync(cid).ConfigureAwait(true)).Should().ContainSingle(f => f.FriendName == "Dave").Subject;
        joinedFriend.Power.Should().Be(3_700UL);
        joinedFriend.ClassId.Should().Be(2);
        joinedFriend.LastOnlineUnixSeconds.Should().Be(1_765_000_000L);
    }
}
