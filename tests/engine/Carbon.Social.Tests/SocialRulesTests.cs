// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Guilds;
using Carbon.Social.Friends;
using Carbon.Social.Guilds;
using FluentAssertions;
using Xunit;

namespace Carbon.Social.Tests;

/// <summary>Friendship, applications, the power floor, the lengths, the request budget and the leaderboard.</summary>
public sealed class SocialRulesTests
{
    private static readonly DateTimeOffset s_start = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(false, 0, 0, FriendshipRefusal.None)]
    [InlineData(false, SocialLimits.MaxFriends - 1, SocialLimits.MaxFriends - 1, FriendshipRefusal.None)]
    [InlineData(true, SocialLimits.MaxFriends, SocialLimits.MaxFriends, FriendshipRefusal.AlreadyFriends)]
    [InlineData(false, SocialLimits.MaxFriends, SocialLimits.MaxFriends, FriendshipRefusal.RequesterListFull)]
    [InlineData(false, 0, SocialLimits.MaxFriends, FriendshipRefusal.TargetListFull)]
    public void Friendship_AlreadyFriendsFirst_ThenTheRequestersList_ThenTheOthers(bool already, int mine, int theirs, FriendshipRefusal expected) =>
        Friendship.Judge(already, mine, theirs).Should().Be(expected);

    [Theory]
    [InlineData(false, 0, 0, GuildApplicationRefusal.None)]
    [InlineData(false, 4, 29, GuildApplicationRefusal.None)]
    [InlineData(true, 5, 30, GuildApplicationRefusal.AlreadyApplied)]
    [InlineData(false, 5, 30, GuildApplicationRefusal.PlayerLimit)]
    [InlineData(false, 0, 30, GuildApplicationRefusal.GuildLimit)]
    public void Application_DuplicateFirst_ThenThePlayersLimit_ThenTheGuilds(bool already, int own, int queued, GuildApplicationRefusal expected) =>
        GuildApplicationRules.Judge(already, own, queued).Should().Be(expected);

    [Theory]
    [InlineData(0UL, 100UL)]
    [InlineData(99UL, 100UL)]
    [InlineData(100UL, 100UL)]
    [InlineData(101UL, 101UL)]
    public void Power_IsNeverShownBelowTheFloor(ulong power, ulong shown) => CharacterPower.Shown(power).Should().Be(shown);

    [Theory]
    [InlineData(1, false, false)]
    [InlineData(2, false, true)]
    [InlineData(3, true, true)]
    [InlineData(4, true, true)]
    [InlineData(5, true, false)]
    [InlineData(20, true, false)]
    [InlineData(21, false, false)]
    public void NameAndTag_HaveTheirLengths(int length, bool name, bool tag)
    {
        GuildNaming.IsNameLength(length).Should().Be(name);
        GuildNaming.IsTagLength(length).Should().Be(tag);
    }

    [Fact]
    public void RequestBudget_TakesUpToTheLimitWithinTheWindow_AndARefusedRequestTakesNothing()
    {
        SocialRateLimiter budget = new();

        budget.TryTake(s_start, 2, 60f).Should().BeTrue();
        budget.TryTake(s_start.AddSeconds(30), 2, 60f).Should().BeTrue();
        budget.TryTake(s_start.AddSeconds(59), 2, 60f).Should().BeFalse();
        budget.TryTake(s_start.AddSeconds(60), 2, 60f).Should().BeTrue();
        budget.TryTake(s_start.AddSeconds(89), 2, 60f).Should().BeFalse();
        budget.TryTake(s_start.AddSeconds(90), 2, 60f).Should().BeTrue();
    }

    [Fact]
    public void Leaderboard_RanksByPower_ThenOnline_ThenMembers_ThenAge_ThenName()
    {
        Guild strong = Make("Strong", 5, 500UL);
        Guild online = Make("Online", 4, 100UL, 100UL);
        Guild two = Make("Two", 3, 100UL, 100UL);
        Guild old = Make("Old", 1, 200UL);
        Guild young = Make("young", 2, 200UL);
        Guild alsoYoung = Make("Also", 2, 200UL);
        HashSet<Guid> here = [online.Members[0].CharacterId];
        List<GuildStanding> standings = [.. new[] { young, two, old, alsoYoung, online, strong }
            .Select(g => GuildStanding.Of(g, id => here.Contains(id) ? 100UL : null))];

        GuildLeaderboard.Rank(standings);

        standings.Select(s => s.Guild.Name).Should().Equal("Strong", "Online", "Two", "Old", "Also", "young");
        standings.Select(s => (int)s.Rank).Should().Equal(1, 2, 3, 4, 5, 6);
    }

    [Theory]
    [InlineData(GuildDirectorySort.Rank, "Big,Crowd,New")]
    [InlineData(GuildDirectorySort.Members, "Crowd,Big,New")]
    [InlineData(GuildDirectorySort.Online, "New,Big,Crowd")]
    [InlineData(GuildDirectorySort.Newest, "New,Crowd,Big")]
    [InlineData((GuildDirectorySort)200, "Big,Crowd,New")]
    public void Directory_SortsStandings_AlikeOnesInRankOrder(GuildDirectorySort sort, string expected)
    {
        Guild big = Make("Big", 1, 900UL);
        Guild crowd = Make("Crowd", 2, 100UL, 100UL, 100UL);
        Guild @new = Make("New", 3, 100UL);
        List<GuildStanding> standings =
        [
            GuildStanding.Of(big, static _ => null),
            GuildStanding.Of(crowd, static _ => null),
            GuildStanding.Of(@new, static _ => 150UL),
        ];
        GuildLeaderboard.Rank(standings);

        GuildLeaderboard.Sort(standings, sort);

        string.Join(',', standings.Select(s => s.Guild.Name)).Should().Be(expected);
    }

    [Fact]
    public void Standing_AddsEachMembersPowerAtLeastTheFloor_LivePowerFirst_AndNamesTheLeader()
    {
        Guild guild = Make("Knights", 1, 10UL, 300UL);
        Guid second = guild.Members[1].CharacterId;

        GuildStanding standing = GuildStanding.Of(guild, id => id == second ? 500UL : null);

        (standing.TotalPower, standing.AveragePower, standing.MemberCount, standing.OnlineCount, standing.LeaderName)
            .Should().Be((600UL, 300UL, 2, 1, "Knights0"));
    }

    private static Guild Make(string name, int day, params ulong[] powers) =>
        Guild.Restore(Guid.NewGuid(), name, name, s_start.AddDays(day), string.Empty, 0,
            [.. powers.Select((power, i) => new GuildMember(Guid.NewGuid(), $"{name}{i}", i == 0 ? GuildRank.Leader : GuildRank.Member, power))]);
}
