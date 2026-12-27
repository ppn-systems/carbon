// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Reflection;
using Carbon.Contracts.Adventures.Achievements.S2C;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Chat.S2C;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Friends.C2S;
using Carbon.Contracts.Social.Friends.S2C;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Guilds.C2S;
using Carbon.Contracts.Social.Guilds.S2C;
using Carbon.Contracts.Social.Parties;
using Carbon.Contracts.Social.Parties.C2S;
using Carbon.Contracts.Social.Parties.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contracts of friends and guilds (ADR-060, ADR-066).</summary>
public sealed class SocialPacketTests
{
    private static readonly string[] s_forbiddenLocationProperties =
    [
        "World",
        "WorldId",
        "Zone",
        "ZoneId",
        "Map",
        "Region",
        "Biome",
        "Position",
        "X",
        "Y",
    ];

    [Fact]
    public void FriendAndGuildCommands_RoundTrip_KeepEveryField()
    {
        using FriendCommand friend = new() { Action = FriendAction.Remove, TargetName = "Bob" };
        using FriendCommand friendCopy = FriendCommand.Deserialize(friend.Serialize());
        Assert.Equal(FriendAction.Remove, friendCopy.Action);
        Assert.Equal("Bob", friendCopy.TargetName);

        using GuildCommand guild = new()
        {
            Action = GuildAction.SetNotice,
            TargetName = string.Empty,
            GuildName = "Rồng Lửa",
            GuildTag = "RL",
            Notice = "Săn boss 20:00",
        };
        using GuildCommand guildCopy = GuildCommand.Deserialize(guild.Serialize());
        Assert.Equal(GuildAction.SetNotice, guildCopy.Action);
        Assert.Equal("Rồng Lửa", guildCopy.GuildName);
        Assert.Equal("RL", guildCopy.GuildTag);
        Assert.Equal("Săn boss 20:00", guildCopy.Notice);

        using ListGuilds dirReq = new()
        {
            SearchQuery = "Rồng",
            Sort = GuildDirectorySort.Online,
            Page = 2,
        };
        using ListGuilds dirReqCopy = ListGuilds.Deserialize(dirReq.Serialize());
        Assert.Equal("Rồng", dirReqCopy.SearchQuery);
        Assert.Equal(GuildDirectorySort.Online, dirReqCopy.Sort);
        Assert.Equal((ushort)2, dirReqCopy.Page);
    }

    [Fact]
    public void FriendListAndPresence_RoundTrip_CarryMetadataWithoutLocation()
    {
        using FriendListChangedEvent list = new()
        {
            Friends =
            [
                new() { Name = "Ann", IsOnline = true, Power = 15_000UL },
                new() { Name = "Bob", Power = 22_000UL, ClassId = (HeroArchetypeClass)2, LastOnlineAtUnixMs = 1_765_000_123_000L },
            ],
        };
        using FriendListChangedEvent listCopy = FriendListChangedEvent.Deserialize(list.Serialize());
        Assert.Equal(list.Friends, listCopy.Friends);

        using FriendPresenceChangedEvent presence = new()
        {
            Friend = new() { Name = "Bob", IsOnline = true, Power = 23_500UL, ClassId = (HeroArchetypeClass)2 },
        };
        using FriendPresenceChangedEvent presenceCopy = FriendPresenceChangedEvent.Deserialize(presence.Serialize());
        Assert.Equal("Bob", presenceCopy.Friend.Name);
        Assert.True(presenceCopy.Friend.IsOnline);
        Assert.Equal(23_500UL, presenceCopy.Friend.Power);
        Assert.Equal((HeroArchetypeClass)2, presenceCopy.Friend.ClassId);
        Assert.Equal(0L, presenceCopy.Friend.LastOnlineAtUnixMs);

        // Owner decision (ADR-060 D3, ADR-066): presence and activity metadata only, never where a friend is.
        string[] wireFields = [.. typeof(FriendWire).GetProperties()
            .Where(p => p.IsDefined(typeof(Nalix.Abstractions.Serialization.SerializeOrderAttribute), inherit: false))
            .Select(p => p.Name)];
        Assert.Equal(["Name", "IsOnline", "Power", "ClassId", "LastOnlineAtUnixMs"], wireFields);

        // Titles and achievements stand beside names, so they are held to the same rule.
        foreach (Type packetType in typeof(SocialOpCode).Assembly.GetTypes().Concat(typeof(AchievementsChangedEvent).Assembly.GetTypes()
            .Where(static t => t.Namespace == typeof(AchievementsChangedEvent).Namespace)))
        {
            // ADR-101 D7: party members are shown on each other's map, and only to each other.
            if (packetType == typeof(PartyVitalsChangedEvent))
            {
                continue;
            }

            foreach (PropertyInfo prop in packetType.GetProperties())
            {
                Assert.DoesNotContain(prop.Name, s_forbiddenLocationProperties, StringComparer.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public void PartyPingAndPartyPingShown_RoundTrip_KeepEveryField()
    {
        using PingParty ping = new() { TileX = -12, TileY = 40_000, Kind = PartyPingKind.Loot };
        using PingParty pingCopy = PingParty.Deserialize(ping.Serialize());
        Assert.Equal((-12, 40_000, PartyPingKind.Loot), (pingCopy.TileX, pingCopy.TileY, pingCopy.Kind));

        using PartyPingedEvent shown = new() { SenderName = "Ann", TileX = 7, TileY = -9, Kind = PartyPingKind.Danger };
        using PartyPingedEvent shownCopy = PartyPingedEvent.Deserialize(shown.Serialize());
        Assert.Equal(("Ann", 7, -9, PartyPingKind.Danger), (shownCopy.SenderName, shownCopy.TileX, shownCopy.TileY, shownCopy.Kind));
    }

    [Fact]
    public void GuildInfoTagsDirectoryBlockedAndApplications_RoundTrip_KeepEveryField()
    {
        using GuildChangedEvent info = new()
        {
            Name = "Knights",
            Tag = "KN",
            MyRank = GuildRank.Officer,
            Members =
            [
                new()
                {
                    Name = "Ann",
                    Rank = GuildRank.Leader,
                    Power = 40_000UL,
                    LastOnlineAtUnixMs = 1_765_000_000_000L,
                },
                new() { Name = "Bob", Rank = GuildRank.Officer, IsOnline = true, Power = 35_000UL, ClassId = (HeroArchetypeClass)1 },
            ],
            CreateCostGold = 10_000U,
            CreatedAtUnixMs = 1_764_000_000_000L,
            Notice = "Welcome knights",
            LeaderboardRank = 1,
            TotalPower = 75_000UL,
        };
        using GuildChangedEvent infoCopy = GuildChangedEvent.Deserialize(info.Serialize());
        Assert.Equal("Knights", infoCopy.Name);
        Assert.Equal("KN", infoCopy.Tag);
        Assert.Equal(GuildRank.Officer, infoCopy.MyRank);
        Assert.Equal(info.Members, infoCopy.Members);
        Assert.Equal(10_000U, infoCopy.CreateCostGold);
        Assert.Equal(1_764_000_000_000L, infoCopy.CreatedAtUnixMs);
        Assert.Equal("Welcome knights", infoCopy.Notice);
        Assert.Equal((ushort)1, infoCopy.LeaderboardRank);
        Assert.Equal(75_000UL, infoCopy.TotalPower);

        using GuildTagsChangedEvent tags = new() { Replace = true, Tags = [new() { Name = "Ann", Tag = "KN" }] };
        using GuildTagsChangedEvent tagsCopy = GuildTagsChangedEvent.Deserialize(tags.Serialize());
        Assert.True(tagsCopy.Replace);
        Assert.Equal(tags.Tags, tagsCopy.Tags);

        using BlockedListChangedEvent blocked = new() { Names = ["Spam", "Troll"] };
        using BlockedListChangedEvent blockedCopy = BlockedListChangedEvent.Deserialize(blocked.Serialize());
        Assert.Equal(["Spam", "Troll"], blockedCopy.Names);

        using ListGuildsReply dir = new()
        {
            Page = 0,
            TotalGuilds = 1,
            TotalAllGuilds = 3,
            Sort = GuildDirectorySort.Rank,
            Guilds =
            [
                new()
                {
                    Rank = 1,
                    Name = "Knights",
                    Tag = "KN",
                    LeaderName = "Ann",
                    MemberCount = 12,
                    OnlineCount = 5,
                    MaxMembers = 50,
                    TotalPower = 420_000UL,
                    AveragePower = 35_000UL,
                    CreatedAtUnixMs = 1_764_000_000_000L,
                    Notice = "Join us",
                },
            ],
            AppliedGuildTags = ["KN"],
        };
        using ListGuildsReply dirCopy = ListGuildsReply.Deserialize(dir.Serialize());
        Assert.Equal((ushort)1, dirCopy.TotalGuilds);
        Assert.Equal((ushort)3, dirCopy.TotalAllGuilds);
        Assert.Equal(dir.Guilds, dirCopy.Guilds);
        Assert.Equal(["KN"], dirCopy.AppliedGuildTags);

        using GuildApplicationsChangedEvent apps = new()
        {
            Applicants =
            [
                new() { Name = "Cid", Power = 18_000UL, ClassId = (HeroArchetypeClass)1, IsOnline = true, AppliedAtUnixMs = 1_765_000_500_000L },
            ],
        };
        using GuildApplicationsChangedEvent appsCopy = GuildApplicationsChangedEvent.Deserialize(apps.Serialize());
        Assert.Equal(apps.Applicants, appsCopy.Applicants);
    }

    [Fact]
    public void WireProtocol_Version_IsAtLeastOne() => Assert.True(WireProtocol.Version >= 1); // ADR-073: v1 baseline
}
