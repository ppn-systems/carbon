// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;
using Carbon.Infrastructure.Persistence.Sqlite;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Friend lists and guilds survive a restart (<c>0029_friends_guilds</c>, ADR-060).</summary>
public sealed class SocialStoreTests
{
    [Fact]
    public async Task SqliteStore_RoundTripsFriendsAndGuilds_AndDeletes()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-social-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            SqliteSchemaMigrator migrator = new(factory);
            await migrator.MigrateAsync().ConfigureAwait(true);
            await migrator.MigrateAsync().ConfigureAwait(true);
            SqliteSocialStore store = new(factory);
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
            await store.SaveGuildAsync(new GuildRecord(guildId, "Rồng Lửa", "RL", created, [members[0], new(cid, "Cid", GuildRank.Member)])).ConfigureAwait(true);

            GuildRecord loaded = (await store.LoadGuildsAsync().ConfigureAwait(true)).Should().ContainSingle().Subject;
            loaded.GuildId.Should().Be(guildId);
            loaded.Name.Should().Be("Rồng Lửa");
            loaded.Tag.Should().Be("RL");
            loaded.CreatedUtc.Should().Be(created);
            loaded.Members.Should().BeEquivalentTo([new GuildMemberRecord(ann, "Ann", GuildRank.Leader), new GuildMemberRecord(cid, "Cid", GuildRank.Member)]);

            await store.DeleteGuildAsync(guildId).ConfigureAwait(true);
            (await store.LoadGuildsAsync().ConfigureAwait(true)).Should().BeEmpty();
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }
}
