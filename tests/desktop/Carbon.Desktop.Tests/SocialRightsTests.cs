// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Guilds;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Social.Tabs;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Who the client offers to invite, asked in one place by the friends tab and the target frame.</summary>
public sealed class SocialRightsTests
{
    [Theory]
    [InlineData(GuildRank.None, "Dax", "", false)]
    [InlineData(GuildRank.Member, "Dax", "", false)]
    [InlineData(GuildRank.Officer, "Dax", "", true)]
    [InlineData(GuildRank.Leader, "Dax", "", true)]
    [InlineData(GuildRank.Leader, "Dax", "XY", false)]
    [InlineData(GuildRank.Leader, "cid", "", false)]
    public void MayInvite_AnOfficerOrLeader_SomeoneWithoutGuildWhoIsNotTheirs(GuildRank rank, string player, string tag, bool expected)
    {
        SocialSnapshot snapshot = SocialSnapshot.Empty with
        {
            GuildName = rank == GuildRank.None ? string.Empty : "Knights",
            MyRank = rank,
            Members = [new GuildMemberEntry("Cid", GuildRank.Member, true)],
        };
        ISocialSession social = Substitute.For<ISocialSession>();
        _ = social.Snapshot.Returns(snapshot);
        _ = social.GetGuildTag(player).Returns(tag);

        GuildMemberRights.MayInvite(snapshot, player, tag).Should().Be(expected);
        SocialFriendsTab.CanInviteToGuild(social, player).Should().Be(expected);
    }
}
