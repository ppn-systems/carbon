// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Social;
using Carbon.Contracts.Social;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The guild permission matrix (ADR-060 D4).</summary>
public sealed class GuildPermissionsTests
{
    [Theory]
    [InlineData(GuildRank.Member, false)]
    [InlineData(GuildRank.Officer, true)]
    [InlineData(GuildRank.Leader, true)]
    public void CanInvite_LeaderAndOfficers(GuildRank actor, bool expected) => GuildPermissions.CanInvite(actor).Should().Be(expected);

    [Theory]
    [InlineData(GuildRank.Member, GuildRank.Member, false)]
    [InlineData(GuildRank.Officer, GuildRank.Member, true)]
    [InlineData(GuildRank.Officer, GuildRank.Officer, false)]
    [InlineData(GuildRank.Officer, GuildRank.Leader, false)]
    [InlineData(GuildRank.Leader, GuildRank.Member, true)]
    [InlineData(GuildRank.Leader, GuildRank.Officer, true)]
    [InlineData(GuildRank.Leader, GuildRank.Leader, false)]
    public void CanKick_OnlyALowerRank(GuildRank actor, GuildRank target, bool expected) => GuildPermissions.CanKick(actor, target).Should().Be(expected);

    [Theory]
    [InlineData(GuildRank.Member, false)]
    [InlineData(GuildRank.Officer, false)]
    [InlineData(GuildRank.Leader, true)]
    public void RanksLeadAndDisband_LeaderOnly(GuildRank actor, bool expected)
    {
        GuildPermissions.CanChangeRanks(actor).Should().Be(expected);
        GuildPermissions.CanTransferLead(actor).Should().Be(expected);
        GuildPermissions.CanDisband(actor).Should().Be(expected);
    }

    [Theory]
    [InlineData(GuildRank.Member, 5, true)]
    [InlineData(GuildRank.Officer, 5, true)]
    [InlineData(GuildRank.Leader, 5, false)]
    [InlineData(GuildRank.Leader, 1, true)]
    public void CanLeave_LeaderOnlyWhenAlone(GuildRank actor, int members, bool expected) => GuildPermissions.CanLeave(actor, members).Should().Be(expected);

    [Theory]
    [InlineData(GuildRank.Member, false)]
    [InlineData(GuildRank.Officer, true)]
    [InlineData(GuildRank.Leader, true)]
    public void NoticeAndApplications_LeaderAndOfficers(GuildRank actor, bool expected)
    {
        GuildPermissions.CanEditNotice(actor).Should().Be(expected);
        GuildPermissions.CanManageApplications(actor).Should().Be(expected);
    }
}
