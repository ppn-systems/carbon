// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Reflection;
using Carbon.Contracts.Adventures.Achievements.S2C;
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
            Names = ["Ann", "Bob"],
            Online = [1, 0],
            Powers = [15_000UL, 22_000UL],
            ClassIds = [0, 2],
            LastOnlineUnixSeconds = [0L, 1_765_000_123L],
        };
        using FriendListChangedEvent listCopy = FriendListChangedEvent.Deserialize(list.Serialize());
        Assert.Equal(["Ann", "Bob"], listCopy.Names);
        Assert.Equal([(byte)1, (byte)0], listCopy.Online);
        Assert.Equal([15_000UL, 22_000UL], listCopy.Powers);
        Assert.Equal([(byte)0, (byte)2], listCopy.ClassIds);
        Assert.Equal([0L, 1_765_000_123L], listCopy.LastOnlineUnixSeconds);

        using FriendPresenceChangedEvent presence = new()
        {
            Name = "Bob",
            Online = true,
            Power = 23_500UL,
            ClassId = 2,
            LastOnlineUnixSeconds = 0L,
        };
        using FriendPresenceChangedEvent presenceCopy = FriendPresenceChangedEvent.Deserialize(presence.Serialize());
        Assert.Equal("Bob", presenceCopy.Name);
        Assert.True(presenceCopy.Online);
        Assert.Equal(23_500UL, presenceCopy.Power);
        Assert.Equal((byte)2, presenceCopy.ClassId);
        Assert.Equal(0L, presenceCopy.LastOnlineUnixSeconds);

        // Owner decision (ADR-060 D3, ADR-066): presence and activity metadata only, never where a friend is.
        string[] wireFields = [.. typeof(FriendPresenceChangedEvent).GetProperties()
            .Where(p => p.IsDefined(typeof(Nalix.Abstractions.Serialization.SerializeOrderAttribute), inherit: false))
            .Select(p => p.Name)];
        Assert.Equal(["Name", "Online", "Power", "ClassId", "LastOnlineUnixSeconds"], wireFields);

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
            MemberNames = ["Ann", "Bob"],
            MemberRanks = [(byte)GuildRank.Leader, (byte)GuildRank.Officer],
            MemberOnline = [0, 1],
            CreateCostGold = 10_000U,
            MemberPowers = [40_000UL, 35_000UL],
            MemberClassIds = [0, 1],
            MemberLastOnlineUnixSeconds = [1_765_000_000L, 0L],
            CreatedUnixSeconds = 1_764_000_000L,
            Notice = "Welcome knights",
            LeaderboardRank = 1,
            TotalPower = 75_000UL,
        };
        using GuildChangedEvent infoCopy = GuildChangedEvent.Deserialize(info.Serialize());
        Assert.Equal("Knights", infoCopy.Name);
        Assert.Equal("KN", infoCopy.Tag);
        Assert.Equal(GuildRank.Officer, infoCopy.MyRank);
        Assert.Equal(["Ann", "Bob"], infoCopy.MemberNames);
        Assert.Equal([(byte)3, (byte)2], infoCopy.MemberRanks);
        Assert.Equal([(byte)0, (byte)1], infoCopy.MemberOnline);
        Assert.Equal(10_000U, infoCopy.CreateCostGold);
        Assert.Equal([40_000UL, 35_000UL], infoCopy.MemberPowers);
        Assert.Equal([(byte)0, (byte)1], infoCopy.MemberClassIds);
        Assert.Equal([1_765_000_000L, 0L], infoCopy.MemberLastOnlineUnixSeconds);
        Assert.Equal(1_764_000_000L, infoCopy.CreatedUnixSeconds);
        Assert.Equal("Welcome knights", infoCopy.Notice);
        Assert.Equal((ushort)1, infoCopy.LeaderboardRank);
        Assert.Equal(75_000UL, infoCopy.TotalPower);

        using GuildTagsChangedEvent tags = new() { Replace = true, Names = ["Ann"], Tags = ["KN"] };
        using GuildTagsChangedEvent tagsCopy = GuildTagsChangedEvent.Deserialize(tags.Serialize());
        Assert.True(tagsCopy.Replace);
        Assert.Equal(["Ann"], tagsCopy.Names);
        Assert.Equal(["KN"], tagsCopy.Tags);

        using BlockedListChangedEvent blocked = new() { Names = ["Spam", "Troll"] };
        using BlockedListChangedEvent blockedCopy = BlockedListChangedEvent.Deserialize(blocked.Serialize());
        Assert.Equal(["Spam", "Troll"], blockedCopy.Names);

        using GuildDirectoryChangedEvent dir = new()
        {
            Page = 0,
            TotalGuilds = 1,
            TotalAllGuilds = 3,
            Sort = GuildDirectorySort.Rank,
            Ranks = [1],
            Names = ["Knights"],
            Tags = ["KN"],
            LeaderNames = ["Ann"],
            MemberCounts = [12],
            OnlineCounts = [5],
            MaxMembers = [50],
            TotalPowers = [420_000UL],
            AveragePowers = [35_000UL],
            CreatedUnixSeconds = [1_764_000_000L],
            Notices = ["Join us"],
            AppliedGuildTags = ["KN"],
        };
        using GuildDirectoryChangedEvent dirCopy = GuildDirectoryChangedEvent.Deserialize(dir.Serialize());
        Assert.Equal((ushort)1, dirCopy.TotalGuilds);
        Assert.Equal((ushort)3, dirCopy.TotalAllGuilds);
        Assert.Equal([(ushort)1], dirCopy.Ranks);
        Assert.Equal(["Knights"], dirCopy.Names);
        Assert.Equal(["KN"], dirCopy.Tags);
        Assert.Equal(["Ann"], dirCopy.LeaderNames);
        Assert.Equal([(byte)12], dirCopy.MemberCounts);
        Assert.Equal([(byte)5], dirCopy.OnlineCounts);
        Assert.Equal([(byte)50], dirCopy.MaxMembers);
        Assert.Equal([420_000UL], dirCopy.TotalPowers);
        Assert.Equal([35_000UL], dirCopy.AveragePowers);
        Assert.Equal([1_764_000_000L], dirCopy.CreatedUnixSeconds);
        Assert.Equal(["Join us"], dirCopy.Notices);
        Assert.Equal(["KN"], dirCopy.AppliedGuildTags);

        using GuildApplicationsChangedEvent apps = new()
        {
            ApplicantNames = ["Cid"],
            ApplicantPowers = [18_000UL],
            ApplicantClassIds = [1],
            ApplicantOnline = [1],
            AppliedUnixSeconds = [1_765_000_500L],
        };
        using GuildApplicationsChangedEvent appsCopy = GuildApplicationsChangedEvent.Deserialize(apps.Serialize());
        Assert.Equal(["Cid"], appsCopy.ApplicantNames);
        Assert.Equal([18_000UL], appsCopy.ApplicantPowers);
        Assert.Equal([(byte)1], appsCopy.ApplicantClassIds);
        Assert.Equal([(byte)1], appsCopy.ApplicantOnline);
        Assert.Equal([1_765_000_500L], appsCopy.AppliedUnixSeconds);
    }

    [Fact]
    public void WireProtocol_Version_IsAtLeastOne() => Assert.True(WireProtocol.Version >= 1); // ADR-073: v1 baseline
}
