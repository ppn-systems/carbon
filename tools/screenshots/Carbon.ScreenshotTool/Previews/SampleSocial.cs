// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Identity;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.S2C;
using Carbon.Desktop.Networking.Social;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>Sample friends and a guild, fed to the client's social session as if the server had pushed them.</summary>
internal static class SampleSocial
{
    /// <summary>Pushes seven friends, online and offline.</summary>
    public static void PushFriends(SocialSession social, long nowUnix)
    {
        using FriendList friends = new()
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
        social.OnFriendList(friends);
    }

    /// <summary>Pushes the guild of <paramref name="self"/>, or with <paramref name="inGuild"/> false the state of a player in none.</summary>
    public static void PushGuild(SocialSession social, string self, bool inGuild, long nowUnix)
    {
        using (GuildInfo guild = new()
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
            TotalPower = inGuild ? 224U : 0U,
            CreateCostGold = 10_000U,
        })
        {
            social.OnGuildInfo(guild);
        }

        if (inGuild)
        {
            using GuildTagSync tags = new() { Replace = true, Names = [self], Tags = ["RL"] };
            social.OnGuildTagSync(tags);
        }
    }
}
