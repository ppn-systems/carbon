// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Identity.Characters;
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
            Names = ["Bao", "Cid", "Linh", "Dax", "Mai", "Long", "Eve"],
            Online = [1, 1, 0, 1, 0, 0, 1],
            Powers = [42_000UL, 38_000UL, 29_000UL, 45_000UL, 31_000UL, 18_000UL, 52_000UL],
            ClassIds =
            [
                (byte)HeroArchetypeClass.Vanguard,
                (byte)HeroArchetypeClass.Ranger,
                (byte)HeroArchetypeClass.Arcanist,
                (byte)HeroArchetypeClass.Vanguard,
                (byte)HeroArchetypeClass.Arcanist,
                (byte)HeroArchetypeClass.Ranger,
                (byte)HeroArchetypeClass.Arcanist,
            ],
            LastOnlineUnixSeconds = [0L, 0L, nowUnix - 1800L, 0L, nowUnix - (5L * 3600L), nowUnix - (2L * 86400L), 0L],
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
            MemberNames = [self],
            MemberRanks = [(byte)GuildRank.Leader],
            MemberOnline = [1],
            MemberPowers = [48_000UL],
            MemberClassIds = [(byte)HeroArchetypeClass.Vanguard],
            MemberLastOnlineUnixSeconds = [0L],
            CreatedUnixSeconds = nowUnix - 86400L,
            TotalPower = 48_000U,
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
            MemberNames = ["Bao", "Cid", self, "Linh"],
            MemberRanks = [(byte)GuildRank.Leader, (byte)GuildRank.Officer, (byte)GuildRank.Member, (byte)GuildRank.Member],
            MemberOnline = [1, 0, 1, 0],
            MemberPowers = [52_000UL, 42_000UL, 36_000UL, 29_000UL],
            MemberClassIds =
            [
                (byte)HeroArchetypeClass.Vanguard,
                (byte)HeroArchetypeClass.Ranger,
                (byte)HeroArchetypeClass.Arcanist,
                (byte)HeroArchetypeClass.Arcanist,
            ],
            MemberLastOnlineUnixSeconds = [0L, nowUnix - (5L * 3600L), 0L, nowUnix - 1800L],
            CreatedUnixSeconds = nowUnix - (45L * 86400L),
            Notice = LongestNotice,
            LeaderboardRank = 3,
            TotalPower = 159_000U,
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
            MemberNames = inGuild ? [self, "Bao", "Cid", "Linh", "Mai", "Tuan"] : [],
            MemberRanks = inGuild ? [(byte)GuildRank.Leader, (byte)GuildRank.Officer, (byte)GuildRank.Member, (byte)GuildRank.Member, (byte)GuildRank.Officer, (byte)GuildRank.Member] : [],
            MemberOnline = inGuild ? [1, 1, 1, 0, 0, 1] : [],
            MemberPowers = inGuild ? [48_000UL, 42_000UL, 38_000UL, 29_000UL, 31_000UL, 36_000UL] : [],
            MemberClassIds = inGuild
                ?
                [
                    (byte)HeroArchetypeClass.Vanguard,
                    (byte)HeroArchetypeClass.Vanguard,
                    (byte)HeroArchetypeClass.Ranger,
                    (byte)HeroArchetypeClass.Arcanist,
                    (byte)HeroArchetypeClass.Arcanist,
                    (byte)HeroArchetypeClass.Ranger,
                ]
                : [],
            MemberLastOnlineUnixSeconds = inGuild ? [0L, 0L, 0L, nowUnix - 1800L, nowUnix - (5L * 3600L), 0L] : [],
            CreatedUnixSeconds = inGuild ? nowUnix - (45L * 86400L) : 0L,
            Notice = inGuild ? "World boss raid tonight at 20:00 — meet at Skyhaven North Gate!" : string.Empty,
            LeaderboardRank = inGuild ? (ushort)3 : (ushort)0,
            TotalPower = inGuild ? 224_000U : 0U,
            CreateCostGold = 10_000U,
        })
        {
            social.OnGuildChangedEvent(guild);
        }

        if (inGuild)
        {
            using GuildTagsChangedEvent tags = new() { Replace = true, Names = [self], Tags = ["RL"] };
            social.OnGuildTagsChangedEvent(tags);
        }
    }
}
