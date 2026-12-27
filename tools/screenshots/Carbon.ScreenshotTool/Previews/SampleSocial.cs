// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Friends.S2C;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Guilds.S2C;
using Carbon.Desktop.Networking.Social;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>Sample friends and a guild, fed to the client's social session as if the server had pushed them.</summary>
internal static class SampleSocial
{
    /// <summary>Pushes seven friends, online and offline.</summary>
    public static void PushFriends(SocialSession social, long nowUnix)
    {
        using FriendListChangedEvent friends = new()
        {
            Friends =
            [
                Friend("Bao", true, 42_000UL, HeroArchetypeClass.Vanguard, 0L),
                Friend("Cid", true, 38_000UL, HeroArchetypeClass.Ranger, 0L),
                Friend("Linh", false, 29_000UL, HeroArchetypeClass.Arcanist, nowUnix - 1800L),
                Friend("Dax", true, 45_000UL, HeroArchetypeClass.Vanguard, 0L),
                Friend("Mai", false, 31_000UL, HeroArchetypeClass.Arcanist, nowUnix - (5L * 3600L)),
                Friend("Long", false, 18_000UL, HeroArchetypeClass.Ranger, nowUnix - (2L * 86400L)),
                Friend("Eve", true, 52_000UL, HeroArchetypeClass.Arcanist, 0L),
            ],
        };
        social.OnFriendListChangedEvent(friends);
    }

    // 160 letters, the longest a notice can be.
    private const string LongestNotice =
        "Tối thứ Bảy lúc 20:00 cả bang tập trung ở cổng bắc Vân Thành để săn trùm thế giớ"
        + "i. Mang theo thuốc hồi máu, sửa giáp trước và đừng đến muộn nhé các bạn của tôi!";

    /// <summary>Pushes a guild of <paramref name="self"/> alone, its leader.</summary>
    public static void PushGuildOfOne(SocialSession social, string self, long nowUnix)
    {
        using GuildChangedEvent guild = new()
        {
            Name = "Rồng Lửa",
            Tag = "RL",
            MyRank = GuildRank.Leader,
            Members = [Member(self, GuildRank.Leader, true, 48_000UL, HeroArchetypeClass.Vanguard, 0L)],
            CreatedAtUnixMs = (nowUnix - 86400L) * 1000L,
            TotalPower = 48_000UL,
            CreateCostGold = 10_000U,
        };
        social.OnGuildChangedEvent(guild);
    }

    /// <summary>Pushes a guild seen by a plain member, <paramref name="self"/>, with the longest notice.</summary>
    public static void PushGuildOfAMember(SocialSession social, string self, long nowUnix)
    {
        using GuildChangedEvent guild = new()
        {
            Name = "Rồng Lửa",
            Tag = "RL",
            MyRank = GuildRank.Member,
            Members =
            [
                Member("Bao", GuildRank.Leader, true, 52_000UL, HeroArchetypeClass.Vanguard, 0L),
                Member("Cid", GuildRank.Officer, false, 42_000UL, HeroArchetypeClass.Ranger, nowUnix - (5L * 3600L)),
                Member(self, GuildRank.Member, true, 36_000UL, HeroArchetypeClass.Arcanist, 0L),
                Member("Linh", GuildRank.Member, false, 29_000UL, HeroArchetypeClass.Arcanist, nowUnix - 1800L),
            ],
            CreatedAtUnixMs = (nowUnix - (45L * 86400L)) * 1000L,
            Notice = LongestNotice,
            LeaderboardRank = 3,
            TotalPower = 159_000UL,
            CreateCostGold = 10_000U,
        };
        social.OnGuildChangedEvent(guild);
    }

    /// <summary>Pushes the guild of <paramref name="self"/>, or with <paramref name="inGuild"/> false the state of a player in none.</summary>
    public static void PushGuild(SocialSession social, string self, bool inGuild, long nowUnix)
    {
        using (GuildChangedEvent guild = new()
        {
            Name = inGuild ? "Rồng Lửa" : string.Empty,
            Tag = inGuild ? "RL" : string.Empty,
            MyRank = inGuild ? GuildRank.Leader : GuildRank.None,
            Members = inGuild
                ?
                [
                    Member(self, GuildRank.Leader, true, 48_000UL, HeroArchetypeClass.Vanguard, 0L),
                    Member("Bao", GuildRank.Officer, true, 42_000UL, HeroArchetypeClass.Vanguard, 0L),
                    Member("Cid", GuildRank.Member, true, 38_000UL, HeroArchetypeClass.Ranger, 0L),
                    Member("Linh", GuildRank.Member, false, 29_000UL, HeroArchetypeClass.Arcanist, nowUnix - 1800L),
                    Member("Mai", GuildRank.Officer, false, 31_000UL, HeroArchetypeClass.Arcanist, nowUnix - (5L * 3600L)),
                    Member("Tuan", GuildRank.Member, true, 36_000UL, HeroArchetypeClass.Ranger, 0L),
                ]
                : [],
            CreatedAtUnixMs = inGuild ? (nowUnix - (45L * 86400L)) * 1000L : 0L,
            Notice = inGuild ? "World boss raid tonight at 20:00 — meet at Skyhaven North Gate!" : string.Empty,
            LeaderboardRank = inGuild ? (ushort)3 : (ushort)0,
            TotalPower = inGuild ? 224_000UL : 0UL,
            CreateCostGold = 10_000U,
        })
        {
            social.OnGuildChangedEvent(guild);
        }

        if (inGuild)
        {
            using GuildTagsChangedEvent tags = new() { Replace = true, Tags = [new GuildTagWire { Name = self, Tag = "RL" }] };
            social.OnGuildTagsChangedEvent(tags);
        }
    }

    // The seconds are those of the sample; the wire carries milliseconds.
    private static FriendWire Friend(string name, bool online, ulong power, HeroArchetypeClass classId, long lastOnlineUnix) =>
        new() { Name = name, IsOnline = online, Power = power, ClassId = classId, LastOnlineAtUnixMs = lastOnlineUnix * 1000L };

    private static GuildMemberWire Member(string name, GuildRank rank, bool online, ulong power, HeroArchetypeClass classId, long lastOnlineUnix) =>
        new() { Name = name, Rank = rank, IsOnline = online, Power = power, ClassId = classId, LastOnlineAtUnixMs = lastOnlineUnix * 1000L };
}
