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
            using SqliteConnection rawConn = await factory.OpenAsync().ConfigureAwait(true);
            Guid dave = Guid.NewGuid();
            Guid acc = Guid.NewGuid();
            await using SqliteCommand insertAcc = rawConn.CreateCommand();
            insertAcc.CommandText = """
                INSERT INTO accounts (id, username, normalized_username, password_hash, password_salt, created_at_utc)
                VALUES (@id, 'daveacc', 'DAVEACC', X'01', X'02', 0);
                """;
            _ = insertAcc.Parameters.AddWithValue("@id", acc.ToString("D"));
            _ = await insertAcc.ExecuteNonQueryAsync().ConfigureAwait(true);

            await using SqliteCommand insertChar = rawConn.CreateCommand();
            insertChar.CommandText = """
                INSERT INTO characters (
                    id, account_id, name, power, appearance, position_x, position_y,
                    current_health, max_health, selected_hotbar_slot, inventory_blob, updated_at_utc,
                    class_id, last_online_utc)
                VALUES (@id, @acc, @name, @lv, X'0102', 0, 0, 100, 100, 0, X'', 0, @cls, @last);
                """;
            _ = insertChar.Parameters.AddWithValue("@id", dave.ToString("D"));
            _ = insertChar.Parameters.AddWithValue("@acc", acc.ToString("D"));
            _ = insertChar.Parameters.AddWithValue("@name", "Dave");
            _ = insertChar.Parameters.AddWithValue("@lv", 3_700);
            _ = insertChar.Parameters.AddWithValue("@cls", 2);
            _ = insertChar.Parameters.AddWithValue("@last", 1_765_000_000_000L);
            _ = await insertChar.ExecuteNonQueryAsync().ConfigureAwait(true);

            await store.AddFriendshipAsync(new FriendRecord(cid, "Cid"), new FriendRecord(dave, "Dave")).ConfigureAwait(true);
            FriendRecord joinedFriend = (await store.LoadFriendsAsync(cid).ConfigureAwait(true)).Should().ContainSingle(f => f.FriendName == "Dave").Subject;
            joinedFriend.Power.Should().Be(3_700UL);
            joinedFriend.ClassId.Should().Be(2);
            joinedFriend.LastOnlineUnixSeconds.Should().Be(1_765_000_000L);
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
