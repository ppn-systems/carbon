// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Reflection;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.C2S;
using Carbon.Contracts.Social.S2C;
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

        using GuildDirectoryRequest dirReq = new()
        {
            SearchQuery = "Rồng",
            Sort = GuildDirectorySort.Online,
            Page = 2,
        };
        using GuildDirectoryRequest dirReqCopy = GuildDirectoryRequest.Deserialize(dirReq.Serialize());
        Assert.Equal("Rồng", dirReqCopy.SearchQuery);
        Assert.Equal(GuildDirectorySort.Online, dirReqCopy.Sort);
        Assert.Equal((ushort)2, dirReqCopy.Page);
    }

    [Fact]
    public void FriendListAndPresence_RoundTrip_CarryMetadataWithoutLocation()
    {
        using FriendList list = new()
        {
            Names = ["Ann", "Bob"],
            Online = [1, 0],
            Levels = [15, 22],
            ClassIds = [0, 2],
            LastOnlineUnixSeconds = [0L, 1_765_000_123L],
        };
        using FriendList listCopy = FriendList.Deserialize(list.Serialize());
        Assert.Equal(["Ann", "Bob"], listCopy.Names);
        Assert.Equal([(byte)1, (byte)0], listCopy.Online);
        Assert.Equal([(ushort)15, (ushort)22], listCopy.Levels);
        Assert.Equal([(byte)0, (byte)2], listCopy.ClassIds);
        Assert.Equal([0L, 1_765_000_123L], listCopy.LastOnlineUnixSeconds);

        using FriendPresence presence = new()
        {
            Name = "Bob",
            Online = true,
            Level = 23,
            ClassId = 2,
            LastOnlineUnixSeconds = 0L,
        };
        using FriendPresence presenceCopy = FriendPresence.Deserialize(presence.Serialize());
        Assert.Equal("Bob", presenceCopy.Name);
        Assert.True(presenceCopy.Online);
        Assert.Equal((ushort)23, presenceCopy.Level);
        Assert.Equal((byte)2, presenceCopy.ClassId);
        Assert.Equal(0L, presenceCopy.LastOnlineUnixSeconds);

        // Owner decision (ADR-060 D3, ADR-066): presence and activity metadata only, never where a friend is.
        string[] wireFields = [.. typeof(FriendPresence).GetProperties()
            .Where(p => p.IsDefined(typeof(Nalix.Abstractions.Serialization.SerializeOrderAttribute), inherit: false))
            .Select(p => p.Name)];
        Assert.Equal(["Name", "Online", "Level", "ClassId", "LastOnlineUnixSeconds"], wireFields);

        foreach (Type packetType in typeof(SocialOpCode).Assembly.GetTypes())
        {
            foreach (PropertyInfo prop in packetType.GetProperties())
            {
                Assert.DoesNotContain(prop.Name, s_forbiddenLocationProperties, StringComparer.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public void GuildInfoTagsDirectoryBlockedAndApplications_RoundTrip_KeepEveryField()
    {
        using GuildInfo info = new()
        {
            Name = "Knights",
            Tag = "KN",
            MyRank = GuildRank.Officer,
            MemberNames = ["Ann", "Bob"],
            MemberRanks = [(byte)GuildRank.Leader, (byte)GuildRank.Officer],
            MemberOnline = [0, 1],
            CreateCostGold = 10_000U,
            MemberLevels = [40, 35],
            MemberClassIds = [0, 1],
            MemberLastOnlineUnixSeconds = [1_765_000_000L, 0L],
            CreatedUnixSeconds = 1_764_000_000L,
            Notice = "Welcome knights",
            LeaderboardRank = 1,
            TotalPower = 75U,
        };
        using GuildInfo infoCopy = GuildInfo.Deserialize(info.Serialize());
        Assert.Equal("Knights", infoCopy.Name);
        Assert.Equal("KN", infoCopy.Tag);
        Assert.Equal(GuildRank.Officer, infoCopy.MyRank);
        Assert.Equal(["Ann", "Bob"], infoCopy.MemberNames);
        Assert.Equal([(byte)3, (byte)2], infoCopy.MemberRanks);
        Assert.Equal([(byte)0, (byte)1], infoCopy.MemberOnline);
        Assert.Equal(10_000U, infoCopy.CreateCostGold);
        Assert.Equal([(ushort)40, (ushort)35], infoCopy.MemberLevels);
        Assert.Equal([(byte)0, (byte)1], infoCopy.MemberClassIds);
        Assert.Equal([1_765_000_000L, 0L], infoCopy.MemberLastOnlineUnixSeconds);
        Assert.Equal(1_764_000_000L, infoCopy.CreatedUnixSeconds);
        Assert.Equal("Welcome knights", infoCopy.Notice);
        Assert.Equal((ushort)1, infoCopy.LeaderboardRank);
        Assert.Equal(75U, infoCopy.TotalPower);

        using GuildTagSync tags = new() { Replace = true, Names = ["Ann"], Tags = ["KN"] };
        using GuildTagSync tagsCopy = GuildTagSync.Deserialize(tags.Serialize());
        Assert.True(tagsCopy.Replace);
        Assert.Equal(["Ann"], tagsCopy.Names);
        Assert.Equal(["KN"], tagsCopy.Tags);

        using BlockedList blocked = new() { Names = ["Spam", "Troll"] };
        using BlockedList blockedCopy = BlockedList.Deserialize(blocked.Serialize());
        Assert.Equal(["Spam", "Troll"], blockedCopy.Names);

        using GuildDirectorySync dir = new()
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
            TotalLevels = [420U],
            AverageLevels = [35],
            CreatedUnixSeconds = [1_764_000_000L],
            Notices = ["Join us"],
            AppliedGuildTags = ["KN"],
        };
        using GuildDirectorySync dirCopy = GuildDirectorySync.Deserialize(dir.Serialize());
        Assert.Equal((ushort)1, dirCopy.TotalGuilds);
        Assert.Equal((ushort)3, dirCopy.TotalAllGuilds);
        Assert.Equal([(ushort)1], dirCopy.Ranks);
        Assert.Equal(["Knights"], dirCopy.Names);
        Assert.Equal(["KN"], dirCopy.Tags);
        Assert.Equal(["Ann"], dirCopy.LeaderNames);
        Assert.Equal([(byte)12], dirCopy.MemberCounts);
        Assert.Equal([(byte)5], dirCopy.OnlineCounts);
        Assert.Equal([(byte)50], dirCopy.MaxMembers);
        Assert.Equal([420U], dirCopy.TotalLevels);
        Assert.Equal([(ushort)35], dirCopy.AverageLevels);
        Assert.Equal([1_764_000_000L], dirCopy.CreatedUnixSeconds);
        Assert.Equal(["Join us"], dirCopy.Notices);
        Assert.Equal(["KN"], dirCopy.AppliedGuildTags);

        using GuildApplicationsSync apps = new()
        {
            ApplicantNames = ["Cid"],
            ApplicantLevels = [18],
            ApplicantClassIds = [1],
            ApplicantOnline = [1],
            AppliedUnixSeconds = [1_765_000_500L],
        };
        using GuildApplicationsSync appsCopy = GuildApplicationsSync.Deserialize(apps.Serialize());
        Assert.Equal(["Cid"], appsCopy.ApplicantNames);
        Assert.Equal([(ushort)18], appsCopy.ApplicantLevels);
        Assert.Equal([(byte)1], appsCopy.ApplicantClassIds);
        Assert.Equal([(byte)1], appsCopy.ApplicantOnline);
        Assert.Equal([1_765_000_500L], appsCopy.AppliedUnixSeconds);
    }

    [Fact]
    public void WireProtocol_Version_IsAtLeast21() => Assert.True(WireProtocol.Version >= 21); // ADR-066: social hub, presence metadata, guild directory & applications
}
