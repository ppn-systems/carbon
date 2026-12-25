// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The guild page's member card: its buttons leave the member's lines readable and stay inside it.</summary>
public sealed class SocialGuildLayoutTests
{
    // Height of one line of the card's small font.
    private const float LineHeight = 14f;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MemberButtons_SitUnderTheMemberLines_AndInsideTheCard(bool invites)
    {
        RectangleF content = SocialModalLayout.ContentRect(SocialModalLayout.WindowRect(1280, 720));
        GuildLayout layout = GuildLayout.For(in content, invites);
        GuildMemberRights all = new(CanPromote: true, CanDemote: false, CanTransfer: true, CanKick: true);

        (RectangleF whisper, RectangleF rank, RectangleF party, RectangleF transfer, RectangleF kick) = layout.Actions(online: true, all);

        float lowest = MathF.Max(GuildLayout.MemberNameTop, MathF.Max(GuildLayout.MemberMetaTop, GuildLayout.MemberPresenceTop));
        whisper.Y.Should().BeGreaterThanOrEqualTo(layout.MemberCard.Y + lowest + LineHeight);
        rank.Y.Should().Be(whisper.Y);
        party.Y.Should().BeGreaterThanOrEqualTo(whisper.Bottom);
        transfer.Y.Should().BeGreaterThanOrEqualTo(party.Bottom);
        kick.Bottom.Should().BeLessThanOrEqualTo(layout.MemberCard.Bottom);
    }

    [Fact]
    public void LeaveButton_EndsTheGuildCard()
    {
        RectangleF content = SocialModalLayout.ContentRect(SocialModalLayout.WindowRect(1280, 720));
        GuildLayout layout = GuildLayout.For(in content, invites: true);

        layout.Leave.Right.Should().Be(layout.GuildCard.Right - 12f);
        layout.Leave.Bottom.Should().Be(layout.GuildCard.Bottom - 12f);
        layout.GuildCard.Bottom.Should().Be(content.Bottom);
    }

    [Fact]
    public void Names_StartAfterTheSignColumn_AtOnePlaceInEveryList()
    {
        RectangleF row = new(100f, 0f, 300f, SocialList.RowHeight);

        SocialRow.SignRect(in row).Width.Should().Be(20f);
        SocialRow.TextX(in row).Should().BeGreaterThanOrEqualTo(SocialRow.SignRect(in row).Right);
    }

    [Theory]
    [InlineData(GuildRank.Leader, GuildRank.Member, true, false, true, true)]
    [InlineData(GuildRank.Leader, GuildRank.Officer, false, true, true, true)]
    [InlineData(GuildRank.Officer, GuildRank.Member, false, false, false, true)]
    [InlineData(GuildRank.Officer, GuildRank.Officer, false, false, false, false)]
    [InlineData(GuildRank.Member, GuildRank.Member, false, false, false, false)]
    public void Rights_OfARankOverAnother_FollowTheServerRules(
        GuildRank mine, GuildRank theirs, bool promote, bool demote, bool transfer, bool kick) =>
        GuildMemberRights.Over(mine, theirs).Should().Be(new GuildMemberRights(promote, demote, transfer, kick));
}
