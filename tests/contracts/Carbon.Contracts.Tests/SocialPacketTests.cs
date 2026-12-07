// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.C2S;
using Carbon.Contracts.Social.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contracts of friends and guilds (ADR-060).</summary>
public sealed class SocialPacketTests
{
    [Fact]
    public void FriendAndGuildCommands_RoundTrip_KeepEveryField()
    {
        using FriendCommand friend = new() { Action = FriendAction.Remove, TargetName = "Bob" };
        using FriendCommand friendCopy = FriendCommand.Deserialize(friend.Serialize());
        Assert.Equal(FriendAction.Remove, friendCopy.Action);
        Assert.Equal("Bob", friendCopy.TargetName);

        using GuildCommand guild = new() { Action = GuildAction.Create, TargetName = string.Empty, GuildName = "Rồng Lửa", GuildTag = "RL" };
        using GuildCommand guildCopy = GuildCommand.Deserialize(guild.Serialize());
        Assert.Equal(GuildAction.Create, guildCopy.Action);
        Assert.Equal("Rồng Lửa", guildCopy.GuildName);
        Assert.Equal("RL", guildCopy.GuildTag);
    }

    [Fact]
    public void FriendListAndPresence_RoundTrip_CarryNamesAndOnlineFlagsOnly()
    {
        using FriendList list = new() { Names = ["Ann", "Bob"], Online = [1, 0] };
        using FriendList listCopy = FriendList.Deserialize(list.Serialize());
        Assert.Equal(["Ann", "Bob"], listCopy.Names);
        Assert.Equal([(byte)1, (byte)0], listCopy.Online);

        using FriendPresence presence = new() { Name = "Bob", Online = true };
        using FriendPresence presenceCopy = FriendPresence.Deserialize(presence.Serialize());
        Assert.Equal("Bob", presenceCopy.Name);
        Assert.True(presenceCopy.Online);

        // Owner decision (ADR-060 D3): presence is online/offline only, never where a friend is.
        string[] wireFields = [.. typeof(FriendPresence).GetProperties()
            .Where(p => p.IsDefined(typeof(Nalix.Abstractions.Serialization.SerializeOrderAttribute), inherit: false))
            .Select(p => p.Name)];
        Assert.Equal(["Name", "Online"], wireFields);
    }

    [Fact]
    public void GuildInfoAndTags_RoundTrip_KeepEveryField()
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
        };
        using GuildInfo infoCopy = GuildInfo.Deserialize(info.Serialize());
        Assert.Equal("Knights", infoCopy.Name);
        Assert.Equal("KN", infoCopy.Tag);
        Assert.Equal(GuildRank.Officer, infoCopy.MyRank);
        Assert.Equal(["Ann", "Bob"], infoCopy.MemberNames);
        Assert.Equal([(byte)3, (byte)2], infoCopy.MemberRanks);
        Assert.Equal([(byte)0, (byte)1], infoCopy.MemberOnline);
        Assert.Equal(10_000U, infoCopy.CreateCostGold);

        using GuildTagSync tags = new() { Replace = true, Names = ["Ann"], Tags = ["KN"] };
        using GuildTagSync tagsCopy = GuildTagSync.Deserialize(tags.Serialize());
        Assert.True(tagsCopy.Replace);
        Assert.Equal(["Ann"], tagsCopy.Names);
        Assert.Equal(["KN"], tagsCopy.Tags);
    }

    [Fact]
    public void WireProtocol_Version_IsAtLeast19() => Assert.True(WireProtocol.Version >= 19); // ADR-060: friends and guilds (18 is P2P trade, 20 is slash commands)
}
